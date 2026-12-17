import { Injectable, PLATFORM_ID, inject, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import * as signalR from '@microsoft/signalr';
import { MensagemChatDto } from './khelpdesk.service';

export interface NovaMensagemEvento {
  conversaId: string;
  mensagem: MensagemChatDto;
}

export interface MensagemApagadaEvento {
  conversaId: string;
  mensagemId: string;
}

@Injectable({ providedIn: 'root' })
export class ChatRealtimeService {
  private readonly platformId = inject(PLATFORM_ID);
  private hubConnection: signalR.HubConnection | null = null;

  private readonly hubUrl = 'http://localhost:5096/hubs/chat';

  readonly conectado = signal(false);
  readonly usuariosOnlineIds = signal<Set<string>>(new Set());
  readonly ultimaMensagemRecebida = signal<NovaMensagemEvento | null>(null);
  readonly ultimaMensagemApagada = signal<MensagemApagadaEvento | null>(null);

  conectar(): void {
    if (!isPlatformBrowser(this.platformId)) return;

    const token = localStorage.getItem('khelpdesk_token');
    if (!token) return;

    // Se já existia uma conexão antiga de outro login, encerra antes de abrir a nova
    if (this.hubConnection) {
      this.desconectar();
    }

    const conn = new signalR.HubConnectionBuilder()
      .withUrl(this.hubUrl, {
        accessTokenFactory: () => localStorage.getItem('khelpdesk_token') || '',
        transport: signalR.HttpTransportType.WebSockets,
        skipNegotiation: true
      })
      .withAutomaticReconnect()
      .build();

    conn.on('NovaMensagem', (evento: NovaMensagemEvento) => {
      this.ultimaMensagemRecebida.set(evento);
    });

    conn.on('MensagemApagada', (evento: MensagemApagadaEvento) => {
      this.ultimaMensagemApagada.set(evento);
    });

    conn.on('UsuariosOnlineIniciais', (ids: string[]) => {
      this.usuariosOnlineIds.set(new Set(ids.map((id) => id.toLowerCase())));
    });

    conn.on('UsuarioFicouOnline', (userId: string) => {
      this.usuariosOnlineIds.update((set) => {
        const novo = new Set(set);
        novo.add(userId.toLowerCase());
        return novo;
      });
    });

    conn.on('UsuarioFicouOffline', (userId: string) => {
      this.usuariosOnlineIds.update((set) => {
        const novo = new Set(set);
        novo.delete(userId.toLowerCase());
        return novo;
      });
    });

    conn.onreconnected(() => this.conectado.set(true));
    conn.onclose(() => {
      this.conectado.set(false);
      this.usuariosOnlineIds.set(new Set());
    });

    this.hubConnection = conn;

    conn
      .start()
      .then(() => this.conectado.set(true))
      .catch((err) => console.error('Erro ao conectar SignalR:', err));
  }

  desconectar(): void {
    if (this.hubConnection) {
      this.hubConnection.stop();
      this.hubConnection = null;
    }
    this.conectado.set(false);
    this.usuariosOnlineIds.set(new Set());
  }
}