namespace KHelpDesk.Domain.Entities;

public class InteracaoChamado
{
    public Guid Id { get; private set; }
    public Guid ChamadoId { get; private set; }
    public Guid AutorId { get; private set; }
    public Usuario? Autor { get; private set; }
    public string Conteudo { get; private set; } = string.Empty;
    public bool EhNotaInterna { get; private set; }
    public bool EhEventoSistema { get; private set; }
    public DateTime CriadoEm { get; private set; }

    protected InteracaoChamado() { }

    public InteracaoChamado(Guid chamadoId, Guid autorId, string conteudo, bool ehNotaInterna, bool ehEventoSistema)
    {
        Id = Guid.NewGuid();
        ChamadoId = chamadoId;
        AutorId = autorId;
        Conteudo = conteudo;
        EhNotaInterna = ehNotaInterna;
        EhEventoSistema = ehEventoSistema;
        CriadoEm = DateTime.UtcNow;
    }
}