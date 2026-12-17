using KHelpDesk.Domain.Enums;

namespace KHelpDesk.Application.DTOs;

public record LoginRequest(string Email, string Senha, string? Codigo2FA = null);

public record AlterarSenhaRequest(string SenhaAtual, string NovaSenha);

public record ResetarSenhaAdminResponse(string SenhaTemporaria);

public record Setup2FAResponse(string ChaveSecreta, string OtpAuthUri);

public record Confirmar2FARequest(string Codigo);

public record Desativar2FARequest(string SenhaAtual);

public record UsuarioDto(
    Guid Id,
    string Nome,
    string Email,
    string Departamento,
    string? Ramal,
    PerfilUsuario Perfil,
    StatusPresenca Presenca,
    bool ExigeTrocaSenha,
    bool DoisFatoresAtivo
);

public record AuthResponse(string Token, UsuarioDto Usuario);

public record CriarUsuarioRequest(
    string Nome,
    string Email,
    string Senha,
    string Departamento,
    PerfilUsuario Perfil,
    string? Ramal
);

public record AtualizarPresencaRequest(StatusPresenca Presenca);