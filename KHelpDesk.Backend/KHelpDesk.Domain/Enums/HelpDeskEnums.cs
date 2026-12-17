namespace KHelpDesk.Domain.Enums;

public enum PerfilUsuario
{
    Sistema = 0,
    Cliente = 1,
    Tecnico = 2,
    Admin = 3
}

public enum StatusPresenca
{
    Online = 1,
    EmAtendimento = 2,
    Ausente = 3,
    Offline = 4
}

public enum StatusChamado
{
    Novo = 1,
    EmAtendimento = 2,
    AguardandoCliente = 3,
    Escalado = 4,
    Resolvido = 5,
    Fechado = 6
}

public enum PrioridadeChamado
{
    Baixa = 1,
    Media = 2,
    Alta = 3,
    Critica = 4
}