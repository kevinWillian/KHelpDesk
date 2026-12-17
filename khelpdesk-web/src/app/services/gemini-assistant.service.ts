import { Injectable, PLATFORM_ID, inject, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import {
  ChamadoResumoDto,
  UsuarioDto,
  ConversaDto
} from './khelpdesk.service';
import { Lang } from '../i18n/translations';

export interface MensagemIa {
  autor: 'user' | 'ai';
  texto: string;
  hora: Date;
}

@Injectable({ providedIn: 'root' })
export class GeminiAssistantService {
  private readonly platformId = inject(PLATFORM_ID);
  private readonly isBrowser = isPlatformBrowser(this.platformId);
  private readonly storageKey = 'khelpdesk_user_gemini_key';

  readonly apiKey = signal<string>(this.carregarChaveSalva());
  readonly pensando = signal<boolean>(false);
  readonly historico = signal<MensagemIa[]>([]);

  private carregarChaveSalva(): string {
    if (!this.isBrowser) return '';
    return localStorage.getItem(this.storageKey) || '';
  }

  salvarChave(chave: string): void {
    const limpa = chave.trim();
    this.apiKey.set(limpa);
    if (this.isBrowser) {
      if (limpa) {
        localStorage.setItem(this.storageKey, limpa);
      } else {
        localStorage.removeItem(this.storageKey);
      }
    }
  }

  limparHistorico(): void {
    this.historico.set([]);
  }

  async perguntar(
    pergunta: string,
    contextoSistema: {
      usuarioLogado: UsuarioDto;
      chamados: ChamadoResumoDto[];
      pessoas: UsuarioDto[];
      onlineIds: Set<string>;
      conversas: ConversaDto[];
      lang: Lang;
    }
  ): Promise<void> {
    const key = this.apiKey();
    if (!key || !pergunta.trim()) return;

    this.historico.update((h) => [...h, { autor: 'user', texto: pergunta, hora: new Date() }]);
    this.pensando.set(true);

    try {
      const promptSistema = this.montarContextoCompacto(contextoSistema);
      const url = `https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent?key=${encodeURIComponent(key)}`;

      const response = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          systemInstruction: {
            parts: [{ text: promptSistema }]
          },
          contents: [
            {
              role: 'user',
              parts: [{ text: pergunta }]
            }
          ],
          generationConfig: {
            temperature: 0.3,
            maxOutputTokens: 1024
          }
        })
      });

      const data = await response.json();

      if (!response.ok) {
        const msgErro = data?.error?.message || `Erro HTTP ${response.status}`;
        throw new Error(msgErro);
      }

      const respostaTexto =
        data?.candidates?.[0]?.content?.parts?.[0]?.text ||
        (contextoSistema.lang === 'pt'
          ? 'Não consegui gerar uma resposta agora.'
          : 'Could not generate a response right now.');

      this.historico.update((h) => [...h, { autor: 'ai', texto: respostaTexto, hora: new Date() }]);
    } catch (err: any) {
      const aviso =
        contextoSistema.lang === 'pt'
          ? `⚠️ Falha ao consultar sua cota Gemini: ${err.message}. Verifique se sua API Key do Google AI Studio está válida.`
          : `⚠️ Failed to query your Gemini quota: ${err.message}. Check if your Google AI Studio API Key is valid.`;

      this.historico.update((h) => [...h, { autor: 'ai', texto: aviso, hora: new Date() }]);
    } finally {
      this.pensando.set(false);
    }
  }

  private montarContextoCompacto(ctx: {
    usuarioLogado: UsuarioDto;
    chamados: ChamadoResumoDto[];
    pessoas: UsuarioDto[];
    onlineIds: Set<string>;
    conversas: ConversaDto[];
    lang: Lang;
  }): string {
    const statusMap: Record<number, string> = {
      1: 'Novo',
      2: 'Em Atendimento',
      3: 'Aguardando Cliente',
      4: 'Resolvido',
      5: 'Fechado'
    };
    const prioMap: Record<number, string> = {
      1: 'Baixa',
      2: 'Média',
      3: 'Alta',
      4: 'Crítica'
    };

    const chamadosResumo = ctx.chamados.slice(0, 40).map((c) => ({
      num: c.numero,
      titulo: c.titulo,
      area: c.categoria,
      status: statusMap[c.status] ?? c.status,
      prioridade: prioMap[c.prioridade] ?? c.prioridade,
      slaEstourado: c.slaEstourado,
      prazo: c.prazoResolucao,
      solicitante: c.solicitanteNome,
      tecnico: c.tecnicoNome || 'Não atribuído'
    }));

    const pessoasResumo = ctx.pessoas.map((p) => ({
      nome: p.nome,
      depto: p.departamento,
      perfil: p.perfil === 3 ? 'Admin' : p.perfil === 2 ? 'Técnico' : 'Cliente',
      onlineAgora: ctx.onlineIds.has(p.id.toLowerCase())
    }));

    const chatsResumo = ctx.conversas.slice(0, 8).map((conv) => ({
      com: conv.outroUsuario.nome,
      ultimasMensagens: conv.mensagens
        .filter((m) => !m.excluida)
        .slice(-3)
        .map((m) => `${m.remetenteNome}: ${m.conteudo}`)
    }));

    const idioma = ctx.lang === 'pt' ? 'Português (Brasil)' : 'English';

    return `Você é o Copiloto Inteligente do sistema KHelpDesk.
Responda sempre em ${idioma}, de forma clara, objetiva e profissional.
Usuário logado: ${ctx.usuarioLogado.nome} (${ctx.usuarioLogado.departamento}).

DADOS ATUAIS DO SISTEMA (JSON):
- Chamados (${ctx.chamados.length}): ${JSON.stringify(chamadosResumo)}
- Equipe/Pessoas (${ctx.pessoas.length}): ${JSON.stringify(pessoasResumo)}
- Conversas Diretas Recentes: ${JSON.stringify(chatsResumo)}

Regras:
1. Baseie suas respostas estritamente nos dados fornecidos acima.
2. Quando citar chamados, inclua o número (#) e o status/SLA.
3. Ajude o usuário a priorizar atendimentos, identificar gargalos, encontrar técnicos online ou redigir respostas para clientes.`;
  }
}