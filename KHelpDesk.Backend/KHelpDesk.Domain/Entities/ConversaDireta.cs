namespace KHelpDesk.Domain.Entities;
using KHelpDesk.Domain.Exceptions;

public class ConversaDireta
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid Usuario1Id { get; private set; }
    public Usuario Usuario1 { get; private set; } = null!;
    public Guid Usuario2Id { get; private set; }
    public Usuario Usuario2 { get; private set; } = null!;
    public DateTime UltimaAtualizacaoEm { get; private set; } = DateTime.UtcNow;

    private readonly List<MensagemDireta> _mensagens = [];
    public IReadOnlyCollection<MensagemDireta> Mensagens => _mensagens.AsReadOnly();

    protected ConversaDireta() { }

    public ConversaDireta(Guid usuario1Id, Guid usuario2Id)
    {
        if (usuario1Id == usuario2Id)
            throw new DomainException("ERR_CHAT_SELF_CONVERSATION", 400);

        // Ordenação canônica evita duplicidade entre o mesmo par de usuários
        if (usuario1Id.CompareTo(usuario2Id) < 0)
        {
            Usuario1Id = usuario1Id;
            Usuario2Id = usuario2Id;
        }
        else
        {
            Usuario1Id = usuario2Id;
            Usuario2Id = usuario1Id;
        }
    }

    public MensagemDireta EnviarMensagem(Guid remetenteId, string conteudoCriptografado)
    {
        if (remetenteId != Usuario1Id && remetenteId != Usuario2Id)
            throw new DomainException("ERR_CHAT_FORBIDDEN", 403);

        var msg = new MensagemDireta(Id, remetenteId, conteudoCriptografado);
        _mensagens.Add(msg);
        UltimaAtualizacaoEm = DateTime.UtcNow;
        return msg;
    }
}

public class MensagemDireta
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ConversaId { get; private set; }
    public Guid RemetenteId { get; private set; }
    public Usuario Remetente { get; private set; } = null!;
    public string Conteudo { get; private set; } = string.Empty;
    public bool Lida { get; private set; } = false;
    public bool Excluida { get; private set; } = false;
    public DateTime EnviadaEm { get; private set; } = DateTime.UtcNow;
    public DateTime? ExcluidaEm { get; private set; }

    protected MensagemDireta() { }

    public MensagemDireta(Guid conversaId, Guid remetenteId, string conteudo)
    {
        ConversaId = conversaId;
        RemetenteId = remetenteId;
        Conteudo = conteudo;
    }

    public void MarcarComoLida() => Lida = true;

    public void Apagar(Guid solicitanteId)
    {
        if (RemetenteId != solicitanteId)
            throw new DomainException("ERR_CHAT_DELETE_NOT_OWNER", 403);

        Excluida = true;
        Conteudo = string.Empty;
        ExcluidaEm = DateTime.UtcNow;
    }
}