import { Component, OnInit, PLATFORM_ID, inject, signal, computed, effect, untracked } from '@angular/core';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { FormsModule } from '@angular/forms';
import * as QRCode from 'qrcode';
import {
  KHelpDeskService,
  UsuarioDto,
  ChamadoResumoDto,
  ChamadoDetalheDto,
  ConversaDto,
  StatusChamado,
  PrioridadeChamado,
  PerfilUsuario,
  StatusPresenca
} from './services/khelpdesk.service';
import { UiFeedbackService } from './services/ui-feedback.service';
import { ChatRealtimeService } from './services/chat-realtime.service';
import { GeminiAssistantService } from './services/gemini-assistant.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App implements OnInit {
  readonly api = inject(KHelpDeskService);
  readonly ui = inject(UiFeedbackService);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly mensagensProcessadas = new Set<string>();

  readonly realtime = inject(ChatRealtimeService);
  readonly naoLidasPorConversa = signal<Record<string, number>>({});
  readonly totalMensagensNaoLidas = computed(() =>
    Object.values(this.naoLidasPorConversa()).reduce((acc, qtd) => acc + qtd, 0)
  );

  readonly gemini = inject(GeminiAssistantService);
  modalIaAberto = signal(false);
  inputChaveGemini = '';
  perguntaIaTexto = '';

  salvarChaveGemini(): void {
    this.gemini.salvarChave(this.inputChaveGemini);
    this.inputChaveGemini = '';
  }

  enviarPerguntaIa(textoCustom?: string): void {
    const pergunta = textoCustom ?? this.perguntaIaTexto;
    if (!pergunta.trim() || !this.usuarioLogado()) return;

    if (!textoCustom) this.perguntaIaTexto = '';

    this.gemini.perguntar(pergunta, {
      usuarioLogado: this.usuarioLogado()!,
      chamados: this.chamados(),
      pessoas: this.pessoas(),
      onlineIds: this.realtime.usuariosOnlineIds(),
      conversas: this.conversasOrdenadas(),
      lang: this.ui.lang()
    });
  }

  constructor() {
    // Escuta novas mensagens em tempo real via SignalR
    effect(() => {
      const evento = this.realtime.ultimaMensagemRecebida();
      if (!evento) return;

      const { conversaId, mensagem } = evento;

      // Evita reprocessar a mesma mensagem ao trocar de aba ou atualizar signals
      if (this.mensagensProcessadas.has(mensagem.id)) return;
      this.mensagensProcessadas.add(mensagem.id);

      // Lê os estados auxiliares sem criar dependências reativas no effect
      untracked(() => {
        const meuId = this.usuarioLogado()?.id;
        const mapaAtual = this.conversasMap();
        const convExistente = mapaAtual[conversaId];

        const visualizandoEssaConversa =
          this.abaAtiva() === 'chat' && this.conversaAtivaId() === conversaId;

        if (convExistente) {
          const jaExiste = convExistente.mensagens.some((m) => m.id === mensagem.id);
          if (!jaExiste) {
            this.conversasMap.update((map) => ({
              ...map,
              [conversaId]: {
                ...convExistente,
                ultimaAtualizacaoEm: mensagem.enviadaEm,
                mensagens: [
                  ...convExistente.mensagens,
                  { ...mensagem, lida: visualizandoEssaConversa || mensagem.remetenteId === meuId }
                ]
              }
            }));
          }
        } else if (mensagem.remetenteId !== meuId) {
          this.api.abrirConversa(mensagem.remetenteId).subscribe((conv) => {
            this.conversasMap.update((map) => ({ ...map, [conv.id]: conv }));
          });
        }

        if (mensagem.remetenteId === meuId) return;

        if (visualizandoEssaConversa) {
          this.limparNaoLidas(conversaId);
          this.api.marcarConversaComoLida(conversaId).subscribe();
        } else {
          this.naoLidasPorConversa.update((map) => ({
            ...map,
            [conversaId]: (map[conversaId] ?? 0) + 1
          }));

          const preview =
            mensagem.conteudo.length > 45
              ? mensagem.conteudo.slice(0, 45) + '...'
              : mensagem.conteudo;

          this.ui.showToast('info', `${this.ui.t('newMessageFrom')} ${mensagem.remetenteNome}:`, preview);
        }
      });
    });

    // Escuta exclusão de mensagens em tempo real
    effect(() => {
      const evento = this.realtime.ultimaMensagemApagada();
      if (!evento) return;

      untracked(() => {
        const { conversaId, mensagemId } = evento;
        const conv = this.conversasMap()[conversaId];
        if (!conv) return;

        this.conversasMap.update((map) => ({
          ...map,
          [conversaId]: {
            ...conv,
            mensagens: conv.mensagens.map((m) =>
              m.id === mensagemId ? { ...m, excluida: true, conteudo: '' } : m
            )
          }
        }));
      });
    });
  }
    

  // Sessão e Navegação
  readonly usuarioLogado = signal<UsuarioDto | null>(null);
  readonly abaAtiva = signal<'chamados' | 'analises' | 'pessoas' | 'chat' | 'seguranca'>('chamados');

  // Login & 2FA
  loginEmail = 'admin@khelpdesk.com';
  loginSenha = '123456';
  loginCodigo2FA = '';
  exigirCampo2FA = signal(false);

  // Modal Obrigatório de 1º Acesso / Troca de Senha
  senhaAtual = '';
  novaSenha = '';
  confirmarNovaSenha = '';

  // Configuração Google Authenticator (2FA)
  setup2FADados = signal<{ chaveSecreta: string; qrDataUrl: string } | null>(null);
  codigoAtivacao2FA = '';
  senhaDesativar2FA = '';

  // Chamados
  readonly chamados = signal<ChamadoResumoDto[]>([]);
  readonly chamadoSelecionado = signal<ChamadoDetalheDto | null>(null);
  readonly filtroStatus = signal<StatusChamado | undefined>(undefined);
  readonly buscaChamado = signal('');
  readonly chamadosFiltrados = computed(() => {
    const termo = this.buscaChamado().trim().toLowerCase();
    const lista = this.chamados();
    if (!termo) return lista;
    return lista.filter((c) =>
      c.titulo.toLowerCase().includes(termo) ||
      String(c.numero).includes(termo) ||
      c.solicitanteNome.toLowerCase().includes(termo) ||
      c.categoria.toLowerCase().includes(termo)
    );
  });
  readonly donutCircunferencia = 2 * Math.PI * 52;
  modalNovoChamado = signal(false);
  novoChamadoForm = {
    titulo: '',
    descricao: '',
    categoria: 'Infraestrutura',
    prioridade: 2 as PrioridadeChamado
  };
  respostaTexto = '';
  respostaNotaInterna = false;

  // Motor de Análises Matemáticas
  readonly analises = computed(() => {
    const lista = this.chamados();
    const total = lista.length;

    const atrasados = lista.filter((c) => c.slaEstourado).length;
    const noPrazo = total - atrasados;

    const concluidosList = lista.filter((c) => c.status === 4 || c.status === 5);
    const concluidos = concluidosList.length;
    const pendentes = lista.filter((c) => c.status === 1 || c.status === 2 || c.status === 3).length;
    const concluidosAntesPrazo = concluidosList.filter((c) => !c.slaEstourado).length;

    const pctNoPrazo = total > 0 ? (noPrazo / total) * 100 : 0;
    const pctAtrasados = total > 0 ? (atrasados / total) * 100 : 0;
    const pctPendentes = total > 0 ? (pendentes / total) * 100 : 0;
    const pctConcluidos = total > 0 ? (concluidos / total) * 100 : 0;
    const taxaAproveitamentoPrazo =
      concluidos > 0 ? (concluidosAntesPrazo / concluidos) * 100 : pctNoPrazo;

    const mapaAreas = new Map<string, number>();
    for (const c of lista) {
      const nomeArea = (c.categoria || 'Geral').trim();
      mapaAreas.set(nomeArea, (mapaAreas.get(nomeArea) ?? 0) + 1);
    }

    const rankingAreas = Array.from(mapaAreas.entries())
      .map(([nome, quantidade]) => ({
        nome,
        quantidade,
        percentual: total > 0 ? (quantidade / total) * 100 : 0
      }))
      .sort((a, b) => b.quantidade - a.quantidade);

    const areaMaisDemandada = rankingAreas.length > 0 ? rankingAreas[0] : null;

    const prioridades = [
      { nivel: 4, labelPt: 'Crítica', labelEn: 'Critical', qtd: lista.filter((c) => c.prioridade === 4).length },
      { nivel: 3, labelPt: 'Alta', labelEn: 'High', qtd: lista.filter((c) => c.prioridade === 3).length },
      { nivel: 2, labelPt: 'Média', labelEn: 'Medium', qtd: lista.filter((c) => c.prioridade === 2).length },
      { nivel: 1, labelPt: 'Baixa', labelEn: 'Low', qtd: lista.filter((c) => c.prioridade === 1).length }
    ].map((p) => ({
      ...p,
      percentual: total > 0 ? (p.qtd / total) * 100 : 0
    }));

    return {
      total,
      noPrazo,
      atrasados,
      concluidos,
      pendentes,
      concluidosAntesPrazo,
      pctNoPrazo,
      pctAtrasados,
      pctPendentes,
      pctConcluidos,
      taxaAproveitamentoPrazo,
      rankingAreas,
      areaMaisDemandada,
      prioridades
    };
  });

  // Pessoas & Admin
  readonly pessoas = signal<UsuarioDto[]>([]);
  buscaPessoa = '';
  modalNovoUsuario = signal(false);
  novoUsuarioForm = {
    nome: '',
    email: '',
    senha: '',
    departamento: '',
    perfil: 1 as PerfilUsuario,
    ramal: ''
  };
  readonly isAdmin = computed(() => this.usuarioLogado()?.perfil === 3);
  readonly isEquipeSuporte = computed(() => {
    const p = this.usuarioLogado()?.perfil;
    return p === 2 || p === 3;
  });

  // Chat Direto & Lista Ordenada por Última Mensagem
  readonly conversasMap = signal<Record<string, ConversaDto>>({});
  readonly conversaAtivaId = signal<string | null>(null);
  readonly conversaAtiva = computed(() => {
    const id = this.conversaAtivaId();
    return id ? this.conversasMap()[id] ?? null : null;
  });
  readonly conversasOrdenadas = computed(() => {
    return Object.values(this.conversasMap()).sort((a, b) => {
      const dataA = this.obterDataUltimaMensagem(a);
      const dataB = this.obterDataUltimaMensagem(b);
      return dataB - dataA;
    });
  });
  mensagemChatTexto = '';

  ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;

    const savedUser = localStorage.getItem('khelpdesk_user');
    const savedToken = localStorage.getItem('khelpdesk_token');
    if (savedUser && savedToken) {
      this.usuarioLogado.set(JSON.parse(savedUser));
      this.carregarDadosIniciais();
      this.realtime.conectar();
    }
  }

  fazerLogin(): void {
    const codigoLimpo = this.loginCodigo2FA.replace(/\D/g, '').trim();

    this.api.login(this.loginEmail, this.loginSenha, codigoLimpo || undefined).subscribe({
      next: (res) => {
        localStorage.setItem('khelpdesk_token', res.token);
        localStorage.setItem('khelpdesk_user', JSON.stringify(res.usuario));
        this.usuarioLogado.set(res.usuario);
        this.exigirCampo2FA.set(false);
        this.loginCodigo2FA = '';
        this.carregarDadosIniciais();
        this.realtime.conectar();
      },
      error: (err) => {
        const codigoErro = err?.error?.code ?? err?.error?.errorCode;
        if (codigoErro === 'ERR_2FA_REQUIRED') {
          this.exigirCampo2FA.set(true);
        } else if (codigoErro === 'ERR_2FA_INVALID_CODE') {
          this.exigirCampo2FA.set(true);
          this.loginCodigo2FA = '';
        }
      }
    });
  }

  sair(): void {
    localStorage.removeItem('khelpdesk_token');
    localStorage.removeItem('khelpdesk_user');
    this.usuarioLogado.set(null);
    this.chamadoSelecionado.set(null);
    this.conversaAtivaId.set(null);
    this.conversasMap.set({});
    this.realtime.desconectar();
    this.naoLidasPorConversa.set({});
    this.mensagensProcessadas.clear();
  }

  carregarDadosIniciais(): void {
    this.carregarChamados();
    this.carregarPessoas(true);
  }

  abrirAbaAnalises(): void {
    this.abaAtiva.set('analises');
    this.carregarChamados(undefined);
  }

  abrirAbaChat(): void {
    this.abaAtiva.set('chat');
    this.sincronizarConversasEmAberto();
  }

  // Troca de Senha
  salvarNovaSenha(): void {
    if (this.novaSenha !== this.confirmarNovaSenha) {
      this.ui.showToast('error', 'passwordMismatch');
      return;
    }

    this.api.alterarSenha(this.senhaAtual, this.novaSenha).subscribe({
      next: () => {
        const atual = this.usuarioLogado();
        if (atual) {
          const atualizado = { ...atual, exigeTrocaSenha: false };
          this.usuarioLogado.set(atualizado);
          localStorage.setItem('khelpdesk_user', JSON.stringify(atualizado));
        }
        this.senhaAtual = '';
        this.novaSenha = '';
        this.confirmarNovaSenha = '';
        this.ui.showToast('success', 'passwordChangedSuccess');
      }
    });
  }

  // Google Authenticator 2FA
  iniciarConfiguracao2FA(): void {
    this.api.iniciar2FA().subscribe({
      next: async (res) => {
        const qrDataUrl = await QRCode.toDataURL(res.otpAuthUri, { width: 200, margin: 1 });
        this.setup2FADados.set({ chaveSecreta: res.chaveSecreta, qrDataUrl });
      }
    });
  }

  confirmarAtivacao2FA(): void {
    this.api.confirmar2FA(this.codigoAtivacao2FA).subscribe({
      next: () => {
        const atual = this.usuarioLogado();
        if (atual) {
          const atualizado = { ...atual, doisFatoresAtivo: true };
          this.usuarioLogado.set(atualizado);
          localStorage.setItem('khelpdesk_user', JSON.stringify(atualizado));
        }
        this.setup2FADados.set(null);
        this.codigoAtivacao2FA = '';
        this.ui.showToast('success', 'twoFactorActivatedSuccess');
      }
    });
  }

  desativar2FA(): void {
    this.api.desativar2FA(this.senhaDesativar2FA).subscribe({
      next: () => {
        const atual = this.usuarioLogado();
        if (atual) {
          const atualizado = { ...atual, doisFatoresAtivo: false };
          this.usuarioLogado.set(atualizado);
          localStorage.setItem('khelpdesk_user', JSON.stringify(atualizado));
        }
        this.senhaDesativar2FA = '';
        this.ui.showToast('info', 'twoFactorDisabledSuccess');
      }
    });
  }

  // Chamados
  carregarChamados(status?: StatusChamado): void {
    this.filtroStatus.set(status);
    this.api.listarChamados(status).subscribe((lista) => this.chamados.set(lista));
  }

  abrirDetalheChamado(id: string): void {
    this.api.detalharChamado(id).subscribe((det) => this.chamadoSelecionado.set(det));
  }

  criarChamado(): void {
    this.api.criarChamado(this.novoChamadoForm).subscribe((criado) => {
      this.modalNovoChamado.set(false);
      this.novoChamadoForm = { titulo: '', descricao: '', categoria: 'Infraestrutura', prioridade: 2 };
      this.carregarChamados(this.filtroStatus());
      this.chamadoSelecionado.set(criado);
    });
  }

  alterarStatusChamado(id: string, novoStatus: StatusChamado): void {
    this.api.moverStatusChamado(id, Number(novoStatus) as StatusChamado).subscribe(() => {
      this.ui.showToast('success', 'ticketStatusUpdated');
      this.abrirDetalheChamado(id);
      this.carregarChamados(this.filtroStatus());
    });
  }

  finalizarChamado(id: string): void {
    this.alterarStatusChamado(id, 4); // 4 = Resolvido
  }

  enviarRespostaChamado(): void {
    const ch = this.chamadoSelecionado();
    if (!ch || !this.respostaTexto.trim()) return;

    this.api.responderChamado(ch.id, this.respostaTexto, this.respostaNotaInterna).subscribe(() => {
      this.respostaTexto = '';
      this.respostaNotaInterna = false;
      this.abrirDetalheChamado(ch.id);
    });
  }

  assumirChamado(id: string): void {
    const meuId = this.usuarioLogado()?.id;
    if (!meuId) return;
    this.api.atribuirTecnico(id, meuId).subscribe(() => {
      this.abrirDetalheChamado(id);
      this.carregarChamados(this.filtroStatus());
    });
  }

  obterNomeStatus(status: StatusChamado): string {
    switch (status) {
      case 1: return this.ui.t('statusNew');
      case 2: return this.ui.t('statusInProgress');
      case 3: return this.ui.t('statusWaiting');
      case 4: return this.ui.t('statusResolved');
      case 5: return this.ui.t('statusClosed');
      default: return '';
    }
  }

  obterClasseStatus(status: StatusChamado): string {
    switch (status) {
      case 1: return 'status-new';
      case 2: return 'status-progress';
      case 3: return 'status-waiting';
      case 4: return 'status-resolved';
      case 5: return 'status-closed';
      default: return '';
    }
  }

  obterNomePrioridade(prioridade: PrioridadeChamado): string {
    switch (prioridade) {
      case 1: return this.ui.t('priorityLow');
      case 2: return this.ui.t('priorityMedium');
      case 3: return this.ui.t('priorityHigh');
      case 4: return this.ui.t('priorityCritical');
      default: return '';
    }
  }

  obterClassePrioridade(prioridade: PrioridadeChamado): string {
    switch (prioridade) {
      case 1: return 'prio-low';
      case 2: return 'prio-medium';
      case 3: return 'prio-high';
      case 4: return 'prio-critical';
      default: return 'prio-medium';
    }
  }

  obterNomePresenca(presenca: StatusPresenca): string {
    switch (presenca) {
      case 1: return this.ui.t('presenceOnline');
      case 2: return this.ui.t('presenceBusy');
      default: return this.ui.t('presenceOffline');
    }
  }

  obterClassePresenca(presenca: StatusPresenca): string {
    switch (presenca) {
      case 1: return 'presence-online';
      case 2: return 'presence-busy';
      default: return 'presence-offline';
    }
  }

  obterNomePerfil(perfil: PerfilUsuario): string {
    switch (perfil) {
      case 3: return this.ui.t('roleAdmin');
      case 2: return this.ui.t('roleTech');
      case 1: return this.ui.t('roleClient');
      default: return this.ui.t('roleSystem');
    }
  }

  obterIniciais(nome: string | undefined): string {
    if (!nome) return '?';
    const partes = nome.trim().split(/\s+/);
    if (partes.length === 1) return partes[0].slice(0, 2).toUpperCase();
    return (partes[0].charAt(0) + partes[partes.length - 1].charAt(0)).toUpperCase();
  }

  fecharModalBackdrop(modal: 'chamado' | 'usuario', event: MouseEvent): void {
    if (event.target !== event.currentTarget) return;
    if (modal === 'chamado') {
      this.modalNovoChamado.set(false);
    } else {
      this.modalNovoUsuario.set(false);
    }
  }

  // Pessoas & Admin Reset
  carregarPessoas(sincronizarChats = false): void {
    this.api.listarPessoas(this.buscaPessoa).subscribe((lista) => {
      this.pessoas.set(lista);
      if (sincronizarChats) {
        this.sincronizarConversasEmAberto(lista);
      }
    });
  }

  criarUsuario(): void {
    this.api.criarUsuario(this.novoUsuarioForm).subscribe(() => {
      this.modalNovoUsuario.set(false);
      this.novoUsuarioForm = { nome: '', email: '', senha: '', departamento: '', perfil: 1, ramal: '' };
      this.carregarPessoas(true);
    });
  }

  resetarSenhaUsuario(usuario: UsuarioDto): void {
    if (!confirm(this.ui.t('resetPasswordConfirm'))) return;

    this.api.resetarSenhaUsuario(usuario.id).subscribe((res) => {
      this.ui.showToast('success', 'tempPasswordGenerated', res.senhaTemporaria);
    });
  }

  // Chat Direto & Ordenação por Última Mensagem
  sincronizarConversasEmAberto(listaUsuarios?: UsuarioDto[]): void {
    const meuId = this.usuarioLogado()?.id;
    const outros = (listaUsuarios ?? this.pessoas()).filter((u) => u.id !== meuId);

    for (const pessoa of outros) {
      this.api.abrirConversa(pessoa.id).subscribe((conv) => {
        if (!conv.mensagens || conv.mensagens.length === 0) return;

        // Registra todas as mensagens já carregadas do banco para o SignalR não notificá-las novamente
        for (const m of conv.mensagens) {
          this.mensagensProcessadas.add(m.id);
        }

        const estaAbertaNaTela =
          this.abaAtiva() === 'chat' && this.conversaAtivaId() === conv.id;

        if (estaAbertaNaTela) {
          // Se já está aberta na tela, garante todas marcadas como lidas e zera o badge
          const convLida: ConversaDto = {
            ...conv,
            mensagens: conv.mensagens.map((m) => ({ ...m, lida: true }))
          };
          this.conversasMap.update((map) => ({ ...map, [conv.id]: convLida }));
          this.limparNaoLidas(conv.id);
          this.api.marcarConversaComoLida(conv.id).subscribe();
        } else {
          // Se NÃO está aberta na tela, atualiza o histórico e conta apenas as não lidas reais
          this.conversasMap.update((map) => ({ ...map, [conv.id]: conv }));
          const qtdNaoLidas = conv.mensagens.filter(
            (m) => !m.lida && m.remetenteId !== meuId
          ).length;

          if (qtdNaoLidas > 0) {
            this.naoLidasPorConversa.update((map) => ({
              ...map,
              [conv.id]: qtdNaoLidas
            }));
          }
        }
      });
    }
  }

  abrirChatCom(pessoa: UsuarioDto): void {
    this.abaAtiva.set('chat');
    this.api.abrirConversa(pessoa.id).subscribe((conv) => {
      this.conversasMap.update((map) => ({ ...map, [conv.id]: conv }));
      this.conversaAtivaId.set(conv.id);
      //signalr
      this.naoLidasPorConversa.update((map) => {
      const copia = { ...map };
      delete copia[conv.id];
      this.limparNaoLidas(conv.id)
      return copia;
    });
    });
    
  }

  selecionarConversa(conversa: ConversaDto): void {
    this.naoLidasPorConversa.update((map) => {
    const copia = { ...map };
    delete copia[conversa.id];
    this.limparNaoLidas(conversa.id)
    return copia;
    });
  
    this.api.abrirConversa(conversa.outroUsuario.id).subscribe((atualizada) => {
      this.conversasMap.update((map) => ({ ...map, [atualizada.id]: atualizada }));
      this.conversaAtivaId.set(atualizada.id);
    });
  }

  private limparNaoLidas(conversaId: string): void {
    this.naoLidasPorConversa.update((map) => {
      if (!map[conversaId]) return map;
      const copia = { ...map };
      delete copia[conversaId];
      return copia;
    });
  }

  enviarMensagemChat(): void {
    const conv = this.conversaAtiva();
    if (!conv || !this.mensagemChatTexto.trim()) return;

    this.api.enviarMensagemChat(conv.id, this.mensagemChatTexto).subscribe((msg) => {
      this.mensagemChatTexto = '';
      const atualizada: ConversaDto = {
        ...conv,
        ultimaAtualizacaoEm: msg.enviadaEm,
        mensagens: [...conv.mensagens, msg]
      };
      this.conversasMap.update((map) => ({ ...map, [conv.id]: atualizada }));
    });
  }

  apagarMensagem(mensagemId: string): void {
    const conv = this.conversaAtiva();
    if (!conv) return;

    this.api.apagarMensagemChat(conv.id, mensagemId).subscribe(() => {
      const atualizada: ConversaDto = {
        ...conv,
        mensagens: conv.mensagens.map((m) =>
          m.id === mensagemId ? { ...m, excluida: true, conteudo: '' } : m
        )
      };
      this.conversasMap.update((map) => ({ ...map, [conv.id]: atualizada }));
      this.ui.showToast('info', 'messageDeletedToast');
    });
  }

  obterDataUltimaMensagem(conv: ConversaDto): number {
    if (conv.mensagens && conv.mensagens.length > 0) {
      const ultima = conv.mensagens[conv.mensagens.length - 1];
      return new Date(ultima.enviadaEm).getTime();
    }
    return new Date(conv.ultimaAtualizacaoEm).getTime();
  }

  obterPreviewUltimaMensagem(conv: ConversaDto): string {
    if (!conv.mensagens || conv.mensagens.length === 0) return '';
    const ultima = conv.mensagens[conv.mensagens.length - 1];
    return ultima.excluida ? `🚫 ${this.ui.t('messageDeleted')}` : ultima.conteudo;
  }

  excluirChamado(id: string): void {
    if (!this.isAdmin()) return;
    if (!confirm(this.ui.t('deleteTicketConfirm'))) return;

    this.api.excluirChamado(id).subscribe(() => {
      if (this.chamadoSelecionado()?.id === id) {
        this.chamadoSelecionado.set(null);
      }
      this.ui.showToast('info', 'ticketDeletedSuccess');
      this.carregarChamados(this.filtroStatus());
    });
  }

  estaOnline(usuarioId: string): boolean {
    return this.realtime.usuariosOnlineIds().has(usuarioId);
  }
}