using KHelpDesk.Domain.Enums;
using KHelpDesk.Domain.Exceptions;

namespace KHelpDesk.Domain.Entities;

public class Chamado
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public int Numero { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public string Descricao { get; private set; } = string.Empty;
    public string Categoria { get; private set; } = string.Empty;
    public StatusChamado Status { get; private set; } = StatusChamado.Novo;
    public PrioridadeChamado Prioridade { get; private set; }

    public Guid SolicitanteId { get; private set; }
    public Usuario Solicitante { get; private set; } = null!;

    public Guid? TecnicoResponsavelId { get; private set; }
    public Usuario? TecnicoResponsavel { get; private set; }

    // Controle de SLA
    public DateTime CriadoEm { get; private set; } = DateTime.UtcNow;
    public DateTime PrazoPrimeiraResposta { get; private set; }
    public DateTime PrazoResolucao { get; private set; }
    public DateTime? PrimeiraRespostaEm { get; private set; }
    public DateTime? ResolvidoEm { get; private set; }
    public DateTime? PausadoDesde { get; private set; }

    public bool SlaEstourado
    {
        get
        {
            if (ResolvidoEm.HasValue)
                return ResolvidoEm.Value > PrazoResolucao;

            if (Status is StatusChamado.Fechado or StatusChamado.AguardandoCliente)
                return false;

            return DateTime.UtcNow > PrazoResolucao;
        }
    }

    private readonly List<InteracaoChamado> _interacoes = [];
    public IReadOnlyCollection<InteracaoChamado> Interacoes => _interacoes.AsReadOnly();

    protected Chamado() { }

    public Chamado(
        int numero,
        string titulo,
        string descricao,
        string categoria,
        PrioridadeChamado prioridade,
        Guid solicitanteId)
    {
        Numero = numero;
        Titulo = titulo;
        Descricao = descricao;
        Categoria = categoria;
        Prioridade = prioridade;
        SolicitanteId = solicitanteId;

        CalcularPrazosSla();
    }

    private void CalcularPrazosSla()
    {
        var (frtHoras, resolucaoHoras) = Prioridade switch
        {
            PrioridadeChamado.Critica => (0.25, 2.0),  // 15 min / 2h
            PrioridadeChamado.Alta    => (1.0, 4.0),   // 1h / 4h
            PrioridadeChamado.Media   => (4.0, 24.0),  // 4h / 24h
            _                         => (8.0, 48.0)   // 8h / 48h
        };

        PrazoPrimeiraResposta = CriadoEm.AddHours(frtHoras);
        PrazoResolucao = CriadoEm.AddHours(resolucaoHoras);
    }

    public InteracaoChamado AtribuirTecnico(Guid tecnicoId, Guid atorId)
    {
        if (Status == StatusChamado.Fechado)
            throw new DomainException("ERR_TICKET_CLOSED", 400);

        TecnicoResponsavelId = tecnicoId;

        if (Status == StatusChamado.Novo)
        {
            Status = StatusChamado.EmAtendimento;
            PrimeiraRespostaEm ??= DateTime.UtcNow;
        }

        var interacao = new InteracaoChamado(
            Id,
            atorId,
            "Técnico atribuído ao atendimento.",
            ehNotaInterna: false,
            ehEventoSistema: true
        );
        _interacoes.Add(interacao);
        return interacao;
    }

    public InteracaoChamado? MoverStatus(StatusChamado novoStatus, Guid atorId)
    {
        if (Status == StatusChamado.Fechado)
            throw new DomainException("ERR_TICKET_CLOSED", 400);

        if (Status == novoStatus)
            return null;

        // Retomada de pausa (compensa o tempo parado no prazo de SLA)
        if (Status == StatusChamado.AguardandoCliente && PausadoDesde.HasValue)
        {
            var tempoPausado = DateTime.UtcNow - PausadoDesde.Value;
            PrazoResolucao = PrazoResolucao.Add(tempoPausado);
            PausadoDesde = null;
        }

        // Reabertura limpa a data de resolução anterior
        if (Status == StatusChamado.Resolvido && novoStatus != StatusChamado.Fechado)
        {
            ResolvidoEm = null;
        }

        // Entrada em pausa
        if (novoStatus == StatusChamado.AguardandoCliente)
        {
            PausadoDesde = DateTime.UtcNow;
        }

        if (novoStatus == StatusChamado.EmAtendimento)
        {
            PrimeiraRespostaEm ??= DateTime.UtcNow;
        }

        if (novoStatus == StatusChamado.Resolvido)
        {
            ResolvidoEm = DateTime.UtcNow;
            PausadoDesde = null;
        }

        Status = novoStatus;

        var interacao = new InteracaoChamado(
            Id,
            atorId,
            $"Status alterado para {novoStatus}.",
            ehNotaInterna: false,
            ehEventoSistema: true
        );
        _interacoes.Add(interacao);
        return interacao;
    }

    public IReadOnlyList<InteracaoChamado> AdicionarMensagem(Guid autorId, string conteudo, bool ehNotaInterna, bool ehEquipeSuporte)
    {
        if (Status == StatusChamado.Fechado)
            throw new DomainException("ERR_TICKET_CLOSED", 400);

        var novasInteracoes = new List<InteracaoChamado>(2);

        if (ehEquipeSuporte && !ehNotaInterna)
        {
            PrimeiraRespostaEm ??= DateTime.UtcNow;
        }

        // Se o cliente respondeu enquanto estava AguardandoCliente, retoma automaticamente
        if (!ehEquipeSuporte && Status == StatusChamado.AguardandoCliente)
        {
            var eventoRetomada = MoverStatus(StatusChamado.EmAtendimento, autorId);
            if (eventoRetomada is not null)
                novasInteracoes.Add(eventoRetomada);
        }

        var mensagem = new InteracaoChamado(
            Id,
            autorId,
            conteudo,
            ehNotaInterna,
            ehEventoSistema: false
        );
        _interacoes.Add(mensagem);
        novasInteracoes.Add(mensagem);

        return novasInteracoes;
    }
}
