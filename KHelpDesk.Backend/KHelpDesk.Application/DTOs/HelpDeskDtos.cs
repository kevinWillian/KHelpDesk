using KHelpDesk.Domain.Enums;

namespace KHelpDesk.Application.DTOs;

// Chamados
public record CriarChamadoRequest(string Titulo, string Descricao, string Categoria, PrioridadeChamado Prioridade);
public record MoverChamadoRequest(StatusChamado NovoStatus);
public record AtribuirTecnicoRequest(Guid TecnicoId);
public record NovaInteracaoRequest(string Conteudo, bool EhNotaInterna);

public record InteracaoDto(Guid Id, string AutorNome, PerfilUsuario AutorPerfil, string Conteudo, bool EhNotaInterna, bool EhEventoSistema, DateTime CriadoEm);

public record ChamadoResumoDto(
    Guid Id,
    int Numero,
    string Titulo,
    string Categoria,
    StatusChamado Status,
    PrioridadeChamado Prioridade,
    string SolicitanteNome,
    string? TecnicoNome,
    DateTime CriadoEm,
    DateTime PrazoResolucao,
    bool SlaEstourado
);

public record ChamadoDetalheDto(
    Guid Id,
    int Numero,
    string Titulo,
    string Descricao,
    string Categoria,
    StatusChamado Status,
    PrioridadeChamado Prioridade,
    UsuarioDto Solicitante,
    UsuarioDto? TecnicoResponsavel,
    DateTime CriadoEm,
    DateTime PrazoPrimeiraResposta,
    DateTime PrazoResolucao,
    DateTime? PrimeiraRespostaEm,
    DateTime? ResolvidoEm,
    bool SlaEstourado,
    List<InteracaoDto> Interacoes
);

// Chat Direto
public record AbrirChatRequest(Guid DestinatarioId);
public record EnviarMensagemChatRequest(string Conteudo);
public record MensagemChatDto(Guid Id, Guid RemetenteId, string RemetenteNome, string Conteudo, bool Lida, bool Excluida, DateTime EnviadaEm);
public record ConversaDto(Guid Id, UsuarioDto OutroUsuario, DateTime UltimaAtualizacaoEm, List<MensagemChatDto> Mensagens);