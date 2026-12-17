import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export type PerfilUsuario = 0 | 1 | 2 | 3; // 0=Sistema, 1=Cliente, 2=Tecnico, 3=Admin
export type StatusPresenca = 1 | 2 | 3; // 1=Online, 2=Ocupado, 3=Offline
export type StatusChamado = 1 | 2 | 3 | 4 | 5;
export type PrioridadeChamado = 1 | 2 | 3 | 4;

export interface UsuarioDto {
  id: string;
  nome: string;
  email: string;
  departamento: string;
  ramal?: string;
  perfil: PerfilUsuario;
  presenca: StatusPresenca;
  exigeTrocaSenha: boolean;
  doisFatoresAtivo: boolean;
}

export interface AuthResponse {
  token: string;
  usuario: UsuarioDto;
}

export interface Setup2FAResponse {
  chaveSecreta: string;
  otpAuthUri: string;
}

export interface ChamadoResumoDto {
  id: string;
  numero: number;
  titulo: string;
  categoria: string;
  status: StatusChamado;
  prioridade: PrioridadeChamado;
  solicitanteNome: string;
  tecnicoNome?: string;
  criadoEm: string;
  prazoResolucao: string;
  slaEstourado: boolean;
}

export interface InteracaoDto {
  id: string;
  autorNome: string;
  autorPerfil: PerfilUsuario;
  conteudo: string;
  ehNotaInterna: boolean;
  ehEventoSistema: boolean;
  criadoEm: string;
}

export interface ChamadoDetalheDto extends ChamadoResumoDto {
  descricao: string;
  solicitante: UsuarioDto;
  tecnicoResponsavel?: UsuarioDto;
  prazoPrimeiraResposta: string;
  primeiraRespostaEm?: string;
  resolvidoEm?: string;
  interacoes: InteracaoDto[];
}

export interface MensagemChatDto {
  id: string;
  remetenteId: string;
  remetenteNome: string;
  conteudo: string;
  lida: boolean;
  excluida: boolean;
  enviadaEm: string;
}

export interface ConversaDto {
  id: string;
  outroUsuario: UsuarioDto;
  ultimaAtualizacaoEm: string;
  mensagens: MensagemChatDto[];
}

@Injectable({ providedIn: 'root' })
export class KHelpDeskService {
  private readonly http = inject(HttpClient);
  // Ajuste a porta caso sua API .NET rode em outra porta (ex: 5000 ou 5248)
  private readonly apiUrl = 'http://localhost:5096/api';

  // Auth & 2FA
  login(email: string, senha: string, codigo2FA?: string): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/auth/login`, {
      email,
      senha,
      codigo2FA: codigo2FA || null
    });
  }

  alterarSenha(senhaAtual: string, novaSenha: string): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/auth/alterar-senha`, { senhaAtual, novaSenha });
  }

  iniciar2FA(): Observable<Setup2FAResponse> {
    return this.http.post<Setup2FAResponse>(`${this.apiUrl}/auth/2fa/setup`, {});
  }

  confirmar2FA(codigo: string): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/auth/2fa/confirmar`, { codigo });
  }

  desativar2FA(senhaAtual: string): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/auth/2fa/desativar`, { senhaAtual });
  }

  // Pessoas
  listarPessoas(busca?: string): Observable<UsuarioDto[]> {
    const query = busca ? `?busca=${encodeURIComponent(busca)}` : '';
    return this.http.get<UsuarioDto[]>(`${this.apiUrl}/pessoas${query}`);
  }

  criarUsuario(payload: {
    nome: string;
    email: string;
    senha: string;
    departamento: string;
    perfil: PerfilUsuario;
    ramal?: string;
  }): Observable<UsuarioDto> {
    return this.http.post<UsuarioDto>(`${this.apiUrl}/pessoas`, payload);
  }

  resetarSenhaUsuario(id: string): Observable<{ senhaTemporaria: string }> {
    return this.http.post<{ senhaTemporaria: string }>(`${this.apiUrl}/pessoas/${id}/resetar-senha`, {});
  }

  atualizarPresenca(presenca: StatusPresenca): Observable<void> {
    return this.http.patch<void>(`${this.apiUrl}/pessoas/presenca`, { presenca });
  }

  // Chamados
  listarChamados(status?: StatusChamado): Observable<ChamadoResumoDto[]> {
    const query = status ? `?status=${status}` : '';
    return this.http.get<ChamadoResumoDto[]>(`${this.apiUrl}/chamados${query}`);
  }

  detalharChamado(id: string): Observable<ChamadoDetalheDto> {
    return this.http.get<ChamadoDetalheDto>(`${this.apiUrl}/chamados/${id}`);
  }

  criarChamado(payload: {
    titulo: string;
    descricao: string;
    categoria: string;
    prioridade: PrioridadeChamado;
  }): Observable<ChamadoDetalheDto> {
    return this.http.post<ChamadoDetalheDto>(`${this.apiUrl}/chamados`, payload);
  }

  moverStatusChamado(id: string, novoStatus: StatusChamado): Observable<void> {
    return this.http.patch<void>(`${this.apiUrl}/chamados/${id}/status`, { novoStatus });
  }

  atribuirTecnico(id: string, tecnicoId: string): Observable<void> {
    return this.http.patch<void>(`${this.apiUrl}/chamados/${id}/atribuir`, { tecnicoId });
  }

  responderChamado(id: string, conteudo: string, ehNotaInterna: boolean): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/chamados/${id}/interacoes`, { conteudo, ehNotaInterna });
  }

  excluirChamado(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/chamados/${id}`);
  }

  // Chat Direto
  abrirConversa(destinatarioId: string): Observable<ConversaDto> {
    return this.http.post<ConversaDto>(`${this.apiUrl}/chats/abrir`, { destinatarioId });
  }

  enviarMensagemChat(conversaId: string, conteudo: string): Observable<MensagemChatDto> {
    return this.http.post<MensagemChatDto>(`${this.apiUrl}/chats/${conversaId}/mensagens`, { conteudo });
  }

  apagarMensagemChat(conversaId: string, mensagemId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/chats/${conversaId}/mensagens/${mensagemId}`);
  }

  marcarConversaComoLida(conversaId: string): Observable<void> {
    return this.http.patch<void>(`${this.apiUrl}/chats/${conversaId}/lida`, {});
  }
}