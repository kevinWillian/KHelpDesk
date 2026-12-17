# 🎫 KHelpDesk — Sistema Corporativo de Gestão de Atendimento e SLA

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat&logo=dotnet)
![Angular 21+](https://img.shields.io/badge/Angular-21+-DD0031?style=flat&logo=angular)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1?style=flat&logo=postgresql)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?style=flat&logo=docker)

O **KHelpDesk** é uma plataforma full-stack de gerenciamento de chamados (Service Desk) e comunicação interna desenvolvida com foco em **arquitetura limpa, regras de negócio reais de SLA, controle de acesso baseado em perfis (RBAC)** e alta performance.

---

## 📋 Visão de Negócio & Requisitos

### Perfis de Acesso (RBAC)
| Perfil | Permissões Principais |
| :--- | :--- |
| **Cliente (Solicitante)** | Abre novos chamados, acompanha exclusivamente os seus tickets, responde solicitações e utiliza o chat interno. |
| **Técnico (Agente)** | Visualiza toda a fila de atendimento, assume chamados, altera status, cria notas internas ocultas ao cliente e responde tickets. |
| **Administrador (Admin)** | Acesso total ao sistema, incluindo cadastro de novos colaboradores, gestão de perfis e indicadores operacionais. |

### Regras de Negócio — Motor de SLA
O cálculo de prazos é encapsulado diretamente na camada de domínio (`KHelpDesk.Domain`), garantindo integridade independente da interface:

| Prioridade | Primeira Resposta (FRT) | Prazo Máximo de Resolução (TTR) |
| :--- | :---: | :---: |
| 🔴 **Crítica** | 15 minutos | 2 horas |
| 🟠 **Alta** | 1 hora | 4 horas |
| 🔵 **Média** | 4 horas | 24 horas |
| ⚪ **Baixa** | 8 horas | 48 horas |

* **Pausa Automática de SLA:** Ao mover um chamado para `AguardandoCliente`, o cronômetro de SLA é pausado. Quando o cliente responde ou o atendimento é retomado, o sistema calcula o tempo decorrido em espera e compensa automaticamente o `PrazoResolucao`.
* **Auditoria de Eventos:** Toda abertura, atribuição de técnico ou mudança de status gera um registro imutável na linha do tempo do chamado.

---

## 🏗️ Arquitetura da Solução

O backend segue os princípios da **Clean Architecture** utilizando o formato moderno de solução **`.slnx`**, separando responsabilidades em quatro camadas:

```mermaid
flowchart TB
    subgraph Frontend ["Frontend (SPA / SSR)"]
        ANG["Angular 21+ (Zoneless + Signals + Standalone)"]
    end

    subgraph Backend ["Backend (.NET 10 Web API)"]
        API["KHelpDesk.Api (Controllers, JWT Auth, CORS)"]
        APP["KHelpDesk.Application (Services, DTOs, Interfaces)"]
        DOM["KHelpDesk.Domain (Entidades, Máquina de Estados, Cálculo SLA)"]
        INF["KHelpDesk.Infrastructure (EF Core 10, Npgsql, Seed)"]
    end

    subgraph Infra ["Infraestrutura"]
        DB[("PostgreSQL 17 (Docker)")]
    end

    ANG <-->|"REST API (JSON + Bearer Token)"| API
    API --> APP
    APP --> DOM
    INF --> APP
    INF <-->|"SQL / Migrations"| DB
```

---

## 🔄 Fluxo de Atendimento (Máquina de Estados)

```mermaid
stateDiagram-v2
    [*] --> Novo : Abertura do Chamado (Calcula SLA)
    Novo --> EmAtendimento : Técnico assume ou envia 1ª resposta
    EmAtendimento --> AguardandoCliente : Solicita informação (Pausa SLA)
    AguardandoCliente --> EmAtendimento : Cliente responde (Compensa SLA)
    EmAtendimento --> Escalado : Escalonamento Nível 2/3
    Escalado --> EmAtendimento : Retorno de análise
    EmAtendimento --> Resolvido : Solução aplicada
    Resolvido --> Fechado : Encerramento definitivo
    Fechado --> [*]
```

---

## 🗄️ Modelo Entidade-Relacionamento (DER)

```mermaid
erDiagram
    USUARIO ||--o{ CHAMADO : "solicita / atende"
    USUARIO ||--o{ INTERACAO_CHAMADO : "escreve"
    CHAMADO ||--o{ INTERACAO_CHAMADO : "possui"
    USUARIO ||--o{ CONVERSA_DIRETA : "participa"
    CONVERSA_DIRETA ||--o{ MENSAGEM_DIRETA : "contém"

    USUARIO {
        uuid Id PK
        string Nome
        string Email UK
        string SenhaHash
        string Departamento
        int Perfil
        int Presenca
        bool Ativo
    }

    CHAMADO {
        uuid Id PK
        int Numero
        string Titulo
        string Categoria
        int Status
        int Prioridade
        uuid SolicitanteId FK
        uuid TecnicoResponsavelId FK
        datetime PrazoPrimeiraResposta
        datetime PrazoResolucao
        datetime SlaPausadoEm
    }

    INTERACAO_CHAMADO {
        uuid Id PK
        uuid ChamadoId FK
        uuid AutorId FK
        string Conteudo
        bool EhNotaInterna
        bool EhEventoSistema
    }

    CONVERSA_DIRETA {
        uuid Id PK
        uuid Usuario1Id FK
        uuid Usuario2Id FK
        datetime UltimaAtualizacaoEm
    }

    MENSAGEM_DIRETA {
        uuid Id PK
        uuid ConversaId FK
        uuid RemetenteId FK
        string Conteudo
        bool Lida
    }
```

---

## 🚀 Como Executar o Projeto Localmente

### Pré-requisitos
* [.NET 10 SDK](https://dotnet.microsoft.com/)
* [Node.js LTS](https://nodejs.org/) + Angular CLI (`npm install -g @angular/cli`)
* [Docker Desktop](https://www.docker.com/)

### 1. Subir o Banco de Dados (PostgreSQL)
Na raiz do projeto, execute:
```powershell
docker compose up -d
```

### 2. Iniciar o Backend (.NET 10 API)
```powershell
cd KHelpDesk.Backend
dotnet run --project KHelpDesk.Api
```
> Na primeira execução, a API aplicará automaticamente as migrations do EF Core e criará os usuários iniciais no PostgreSQL.

### 3. Iniciar o Frontend (Angular)
Em outro terminal:
```powershell
cd khelpdesk-web
npm install
ng serve
```
Acesse **`http://localhost:4200`** no navegador.

---

## 🔑 Credenciais de Demonstração (Seed Inicial)

| Perfil | E-mail | Senha |
| :--- | :--- | :--- |
| **Administrador** | `admin@khelpdesk.com` | `123456` |
| **Técnico** | `tecnico@khelpdesk.com` | `123456` |
| **Cliente** | `cliente@khelpdesk.com` | `123456` |

---

## 📁 Estrutura de Pastas

```text
KHelpDesk/
├── docker-compose.yml          # Container PostgreSQL 17
├── README.md                   # Documentação arquitetural e de negócio
├── KHelpDesk.Backend/          # Solução .NET 10 (.slnx)
│   ├── KHelpDesk.slnx
│   ├── KHelpDesk.Domain/       # Entidades, Enums e Regras de SLA
│   ├── KHelpDesk.Application/  # Casos de uso, Serviços e DTOs
│   ├── KHelpDesk.Infrastructure/# AppDbContext, Migrations e Seeder
│   └── KHelpDesk.Api/          # Controllers REST, JWT e CORS
└── khelpdesk-web/              # Aplicação SPA/SSR Angular 21+
```