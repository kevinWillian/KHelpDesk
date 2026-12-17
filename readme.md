# KHelpDesk — Plataforma Corporativa de Service Desk, Tempo Real e Copiloto IA

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Angular](https://img.shields.io/badge/Angular-Signals%20%7C%20Standalone-DD0031?logo=angular)](https://angular.dev/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-17%20(Docker)-4169E1?logo=postgresql)](https://www.postgresql.org/)
[![SignalR](https://img.shields.io/badge/Realtime-SignalR%20WebSockets-0891B2)](#)
[![Gemini AI](https://img.shields.io/badge/AI-Gemini%20BYOK-2563EB)](#)

Sistema corporativo de gestão de chamados (Helpdesk), controle de SLA, mensageria criptografada em tempo real e assistência operacional por IA. Projetado com foco em **engenharia de requisitos, governança de segurança, separação de responsabilidades (Clean Architecture)** e **viabilidade de custo (arquitetura BYOK para IA)**.

---

## 1. Visão de Negócio e Problema Resolvido

Equipes internas (TI, RH, Financeiro, Operações) frequentemente perdem visibilidade sobre prazos de atendimento (SLA), priorização de incidentes críticos e comunicação rápida entre solicitantes e técnicos. O **KHelpDesk** centraliza esse ciclo em uma única plataforma bilíngue (**PT/EN**), oferecendo:

- **Rastreabilidade ponta a ponta** do ciclo de vida do chamado (criação, 1ª resposta, prazo de resolução e encerramento).
- **Indicadores gerenciais em tempo real** (saúde de SLA, taxa de aproveitamento de prazo, gargalos por área e criticidade).
- **Comunicação direta segura** (chat criptografado com presença real baseada em conexão ativa).
- **Apoio à decisão com IA a custo zero de infraestrutura**, permitindo que cada analista conecte sua própria cota gratuita do Google AI Studio.

---

## 2. Arquitetura do Sistema

O projeto adota **Clean Architecture** no backend (`.NET 10`) desacoplado de uma SPA reativa em **Angular (Signals)**, com banco relacional containerizado em **Docker** e processamento de IA desacoplado no cliente (*Bring Your Own Key*).

```mermaid
flowchart TB
    subgraph Client["Frontend — Angular (SPA Bilíngue PT/EN)"]
        UI["Interface Soft-Blue (Topbar + Abas)"]
        SIG["Estado Reativo (Signals / Computed / Effects)"]
        SR_CLI["ChatRealtimeService (@microsoft/signalr)"]
        AI_SVC["GeminiAssistantService (BYOK)"]
        UI <--> SIG
        SIG <--> SR_CLI
        SIG <--> AI_SVC
    end

    subgraph Backend["Backend — ASP.NET Core (.NET 10)"]
        API["KHelpDesk.Api (Controllers + JWT + Rate Limit)"]
        HUB["ChatHub (/hubs/chat)"]
        TRK["OnlineUsersTracker (Singleton em Memória)"]
        APP["KHelpDesk.Application (Services & DTOs)"]
        DOM["KHelpDesk.Domain (Entidades, Enums & Regras)"]
        INFRA["KHelpDesk.Infrastructure (EF Core 10 + AES + TOTP)"]

        API --> APP
        API --> HUB
        HUB <--> TRK
        APP --> DOM
        APP --> INFRA
    end

    subgraph Data["Infraestrutura (Docker)"]
        DB[("PostgreSQL 17\npgvector/pgvector:pg17")]
    end

    subgraph External["IA Externa (Cota do Usuário)"]
        GEM["Google Generative Language API\n(models/gemini-3.5-flash-lite)"]
    end

    UI -->|"HTTPS REST + Bearer JWT"| API
    SR_CLI <-->|"WebSocket (?access_token=JWT)"| HUB
    INFRA <-->|"Npgsql / EF Core"| DB
    AI_SVC -.->|"Fetch Direto (Chave no localStorage)"| GEM
```

---

## 3. Regras de Negócio (Especificação Funcional)

| Código | Regra de Negócio | Implementação Técnica |
| :--- | :--- | :--- |
| **RN01** | **Troca obrigatória no 1º acesso / reset:** Usuários recém-criados ou com senha resetada pelo Admin ficam bloqueados em um modal obrigatório até redefinirem sua senha. | Flag `exigeTrocaSenha` validada no login e persistida no estado da sessão. |
| **RN02** | **Autenticação em Dois Fatores (2FA):** Se o usuário ativar o Google Authenticator, o login exige código TOTP de 6 dígitos antes de emitir o JWT. | Backend retorna `ERR_2FA_REQUIRED`; validação via `TotpService` e QR Code gerado no cliente. |
| **RN03** | **Segregação de Funções (RBAC):** Apenas `Técnico` e `Admin` podem assumir chamados, alterar status, finalizar ou registrar notas internas. | Validação por perfil (`PerfilUsuario`: 1=Cliente, 2=Técnico, 3=Admin) na API e na UI. |
| **RN04** | **Exclusão restrita de chamados:** Somente o `Admin` pode excluir permanentemente um chamado e suas interações vinculadas. | Rota `DELETE /api/chamados/{id}` protegida com `[Authorize(Roles = "Admin")]`. |
| **RN05** | **Controle de SLA e Métricas:** Todo chamado possui data de criação, prazo de 1ª resposta e prazo final de resolução. Chamados que excedem o prazo são sinalizados como `slaEstourado`. | Cálculo contínuo de KPIs e ranking por área via Angular `computed` signals. |
| **RN06** | **Privacidade e Soft Delete no Chat:** Mensagens diretas são criptografadas em repouso. O remetente pode apagar apenas mensagens próprias, mantendo o registro de exclusão lógica. | `AesEncryptionService` + flag `excluida = true` propagada via evento `MensagemApagada`. |
| **RN07** | **Presença Online Real:** Um usuário só aparece *Online* enquanto possuir ao menos uma aba aberta conectada ao WebSocket (tokens válidos com aba fechada permanecem *Offline*). | `OnlineUsersTracker` (`ConcurrentDictionary<userId, HashSet<connectionId>>`) com IDs normalizados em minúsculas. |
| **RN08** | **Leitura Persistida sem Duplicidade:** Mensagens recebidas com a conversa aberta na tela são marcadas automaticamente como lidas no banco; mensagens recebidas fora da conversa geram *toast* e incrementam o *badge*. | `PATCH /api/chats/{id}/lida` + isolamento reativo com `untracked()` e `Set` de IDs processados. |

### Matriz de Permissões (RBAC)

| Funcionalidade | Cliente (`1`) | Técnico (`2`) | Admin (`3`) |
| :--- | :---: | :---: | :---: |
| Abrir chamados e responder interações públicas | ✅ | ✅ | ✅ |
| Visualizar datas de criação, prazos SLA e Análises | ✅ | ✅ | ✅ |
| Assumir chamado, alterar status e finalizar | ❌ | ✅ | ✅ |
| Registrar notas internas no chamado | ❌ | ✅ | ✅ |
| Excluir chamados permanentemente | ❌ | ❌ | ✅ |
| Cadastrar novos usuários e gerar senha temporária | ❌ | ❌ | ✅ |
| Chat direto criptografado, 2FA e Copiloto IA (BYOK) | ✅ | ✅ | ✅ |

---

## 4. Modelagem de Dados e Fluxos (Diagramas Reais)

### 4.1 Modelo Entidade-Relacionamento (DER)

```mermaid
erDiagram
    USUARIO ||--o{ CHAMADO : "solicita"
    USUARIO ||--o{ CHAMADO : "atende (técnico)"
    CHAMADO ||--o{ INTERACAO_CHAMADO : "possui"
    USUARIO ||--o{ INTERACAO_CHAMADO : "escreve"
    USUARIO ||--o{ CONVERSA_DIRETA : "participa (A/B)"
    CONVERSA_DIRETA ||--o{ MENSAGEM_CHAT : "contém"
    USUARIO ||--o{ MENSAGEM_CHAT : "envia"

    USUARIO {
        guid Id PK
        string Nome
        string Email UK
        string SenhaHash
        string Departamento
        int Perfil "1=Cliente, 2=Tecnico, 3=Admin"
        bool ExigeTrocaSenha
        bool DoisFatoresAtivo
        string ChaveSecreta2FA
    }

    CHAMADO {
        guid Id PK
        int Numero UK
        string Titulo
        string Descricao
        string Categoria
        int Prioridade "1=Baixa .. 4=Critica"
        int Status "1=Novo .. 5=Fechado"
        datetime CriadoEm
        datetime PrazoPrimeiraResposta
        datetime PrazoResolucao
        datetime ResolvidoEm
        guid SolicitanteId FK
        guid TecnicoResponsavelId FK
    }

    INTERACAO_CHAMADO {
        guid Id PK
        guid ChamadoId FK
        guid AutorId FK
        string Conteudo
        bool EhNotaInterna
        bool EhEventoSistema
        datetime CriadoEm
    }

    CONVERSA_DIRETA {
        guid Id PK
        guid UsuarioAId FK
        guid UsuarioBId FK
        datetime UltimaAtualizacaoEm
    }

    MENSAGEM_CHAT {
        guid Id PK
        guid ConversaId FK
        guid RemetenteId FK
        string ConteudoCriptografado
        bool Lida
        bool Excluida
        datetime EnviadaEm
    }
```

---

### 4.2 Máquina de Estados do Chamado

```mermaid
stateDiagram-v2
    [*] --> Novo : Solicitante cria chamado (SLA iniciado)
    Novo --> EmAtendimento : Técnico assume ou altera status
    EmAtendimento --> AguardandoCliente : Solicita informação ao cliente
    AguardandoCliente --> EmAtendimento : Cliente responde
    EmAtendimento --> Resolvido : Botão "Finalizar Chamado" (grava ResolvidoEm)
    AguardandoCliente --> Resolvido : Finalização direta
    Resolvido --> Fechado : Encerramento definitivo
    Fechado --> [*]

    Novo --> Excluido : Exclusão física (Somente Admin)
    EmAtendimento --> Excluido : Exclusão física (Somente Admin)
    Resolvido --> Excluido : Exclusão física (Somente Admin)
    Excluido --> [*]
```

---

### 4.3 Fluxo de Autenticação, 2FA e 1º Acesso

```mermaid
flowchart TD
    A["POST /api/auth/login (Email + Senha)"] --> B{"Credenciais válidas?"}
    B -- "Não" --> C["HTTP 401 + Toast de erro"]
    B -- "Sim" --> D{"2FA (TOTP) ativo?"}
    D -- "Sim, sem código" --> E["Retorna ERR_2FA_REQUIRED\nExibe campo de 6 dígitos"]
    E --> A
    D -- "Sim, código válido" --> F["Emite Token JWT"]
    D -- "Não" --> F
    F --> G{"exigeTrocaSenha == true?"}
    G -- "Sim" --> H["Bloqueia tela com Modal\nde Troca de Senha"]
    H --> I["Atualiza senha + libera acesso"]
    G -- "Não" --> I
    I --> J["Conecta SignalR (/hubs/chat)\nMarca usuário Online em tempo real"]
```

---

### 4.4 Sequência de Chat ao Vivo, Presença e Leitura (SignalR)

```mermaid
sequenceDiagram
    actor U1 as Usuário A (Remetente)
    participant API as ChatsController (.NET)
    participant DB as PostgreSQL (AES)
    participant HUB as ChatHub (SignalR)
    actor U2 as Usuário B (Destinatário)

    U1->>API: POST /api/chats/{id}/mensagens
    API->>DB: Criptografa e salva Mensagem (Lida = false)
    API->>HUB: Clients.Users(B, A).SendAsync("NovaMensagem")
    HUB-->>U2: Evento "NovaMensagem" via WebSocket

    alt U2 está na aba Chat com essa conversa aberta
        U2->>U2: Renderiza mensagem ao vivo + zera badge
        U2->>API: PATCH /api/chats/{id}/lida
        API->>DB: Atualiza Lida = true
    else U2 está em outra aba (Chamados, Análises, etc.)
        U2->>U2: Incrementa badge na Topbar + exibe Toast com prévia
    end
```

---

### 4.5 Arquitetura do Copiloto IA (BYOK — Custo Zero)

```mermaid
flowchart LR
    subgraph Browser["Navegador do Usuário (Angular)"]
        KEY["API Key Gratuita\n(localStorage)"]
        CTX["Coleta em Memória\n• Chamados & SLAs\n• Equipe & Status Online\n• Últimas Mensagens"]
        PROMPT["Monta System Instruction\n+ Pergunta do Usuário"]
        KEY --> PROMPT
        CTX --> PROMPT
    end

    PROMPT -->|"HTTPS POST (Sem passar pelo Backend .NET)"| GEM["Google Gemini API\ngemini-3.5-flash-lite"]
    GEM -->|"Resposta contextualizada (PT/EN)"| DRAWER["Gaveta Lateral\nAssistente IA"]
```

---

## 5. Decisões Arquiteturais (ADRs Resumidas)

1. **ADR-01 — IA Client-Side no modelo BYOK (*Bring Your Own Key*):**
   - *Contexto:* Integrar LLMs no backend gera custos variáveis por token e exige gestão de faturamento/limites por cliente.
   - *Decisão:* O usuário fornece sua própria chave gratuita do Google AI Studio (`aistudio.google.com/apikey`), armazenada apenas no `localStorage` do navegador, comunicando-se diretamente com `gemini-3.5-flash-lite`.
   - *Benefício:* Custo zero de API para o servidor, privacidade da chave e desacoplamento total do backend `.NET`.
2. **ADR-02 — Presença em Tempo Real via SignalR (`OnlineUsersTracker`):**
   - *Contexto:* Persistir status online/offline apenas em coluna de banco gera falsos positivos quando o usuário fecha a aba sem fazer logout.
   - *Decisão:* Rastrear `ConnectionId` por `UserId` normalizado em memória no ciclo `OnConnectedAsync` / `OnDisconnectedAsync`, suportando múltiplas abas simultâneas.
3. **ADR-03 — Análises Calculadas com Angular `computed` Signals:**
   - *Contexto:* Evitar múltiplas chamadas redundantes de agregação enquanto a base de chamados já está carregada em memória.
   - *Decisão:* Derivar KPIs, barra empilhada de SLA, gráfico de rosca e ranking dinâmico por categoria de forma puramente reativa via `computed()`.
4. **ADR-04 — Prevenção de Loops Reativos em Notificações:**
   - *Contexto:* Ler signals auxiliares dentro de `effect()` reprocessava o último evento do SignalR ao trocar de aba.
   - *Decisão:* Isolar leituras auxiliares com `untracked()` e manter um `Set<string>` de IDs de mensagens já processadas.

---

## 6. Contratos de API (Principais Endpoints)

| Módulo | Método | Rota | Acesso | Descrição |
| :--- | :---: | :--- | :--- | :--- |
| **Auth** | `POST` | `/api/auth/login` | Público | Autenticação JWT com suporte a desafio 2FA (`ERR_2FA_REQUIRED`). |
| **Auth** | `POST` | `/api/auth/alterar-senha` | Autenticado | Troca de senha (1º acesso obrigatório ou aba Segurança). |
| **Auth** | `POST` | `/api/auth/2fa/iniciar` | Autenticado | Gera segredo TOTP e URI `otpauth://` para QR Code. |
| **Chamados** | `GET` | `/api/chamados?status=` | Autenticado | Lista chamados com filtro opcional por status. |
| **Chamados** | `POST` | `/api/chamados` | Autenticado | Abre novo chamado com cálculo automático de prazos SLA. |
| **Chamados** | `PATCH` | `/api/chamados/{id}/status` | `Tecnico` / `Admin` | Move status do chamado ou finaliza atendimento. |
| **Chamados** | `DELETE` | `/api/chamados/{id}` | `Admin` | Exclui permanentemente o chamado e suas interações. |
| **Pessoas** | `POST` | `/api/pessoas/{id}/reset-senha` | `Admin` | Gera senha temporária e força troca no próximo login. |
| **Chat** | `POST` | `/api/chats/abrir` | Autenticado | Abre ou recupera conversa direta com histórico descriptografado. |
| **Chat** | `POST` | `/api/chats/{id}/mensagens` | Autenticado | Envia mensagem criptografada e notifica via SignalR. |
| **Chat** | `PATCH` | `/api/chats/{id}/lida` | Autenticado | Persiste leitura das mensagens recebidas na conversa. |
| **Chat** | `DELETE` | `/api/chats/{id}/mensagens/{msgId}` | Autenticado | Soft delete de mensagem própria com propagação em tempo real. |
| **Realtime** | `WS` | `/hubs/chat` | Autenticado (JWT) | Hub SignalR (`NovaMensagem`, `MensagemApagada`, `UsuarioFicouOnline/Offline`). |

---

## 7. Como Executar Localmente

### Pré-requisitos
- **.NET 10 SDK**
- **Node.js (LTS v22 ou v24)** e **Angular CLI** (`npm install -g @angular/cli`)
- **Docker Desktop** (dispensa instalação local do PostgreSQL)

### Passo a passo

1. **Subir o PostgreSQL 17 via Docker:**
   ```bash
   docker compose up -d
   ```

2. **Executar a API (.NET 10):**
   ```bash
   dotnet run --project KHelpDesk.Api
   ```
   > Confira a porta exibida no terminal (ex.: `http://localhost:5000`) e alinhe `apiUrl` (`khelpdesk.service.ts`) e `hubUrl` (`chat-realtime.service.ts`).

3. **Executar o Frontend (Angular):**
   ```bash
   npm install
   ng serve
   ```
   Acesse `http://localhost:4200`.

> **Nota para Windows PowerShell:** caso a execução do `npm` seja bloqueada pela política de scripts, execute:
> ```powershell
> Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned
> ```

### Roteiro Rápido de Demonstração (Entrevista / Portfólio)
- **Presença & Chat ao Vivo:** Abra uma janela normal (ex.: Admin) e uma **Janela Anônima** (ex.: Técnico) para evitar conflito de `localStorage`. Envie mensagens com o outro usuário fora da aba Chat para demonstrar o *toast* e o *badge* ao vivo; feche a janela anônima para demonstrar a transição instantânea para *Offline*.
- **Copiloto IA:** Clique em **✨ Assistente IA**, informe uma chave gratuita do [Google AI Studio](https://aistudio.google.com/apikey) e teste perguntas como *"Quais chamados estão com SLA estourado e quem está online para assumir?"*.