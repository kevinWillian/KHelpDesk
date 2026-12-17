using KHelpDesk.Domain.Enums;
using KHelpDesk.Domain.Exceptions;

namespace KHelpDesk.Domain.Entities;

public class Usuario
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Nome { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string SenhaHash { get; private set; } = string.Empty;
    public string Departamento { get; private set; } = string.Empty;
    public string? Ramal { get; private set; }
    public PerfilUsuario Perfil { get; private set; }
    public StatusPresenca Presenca { get; private set; } = StatusPresenca.Online;
    public bool Ativo { get; private set; } = true;
    public DateTime CriadoEm { get; private set; } = DateTime.UtcNow;

    // Segurança: 1º Acesso e 2FA (TOTP)
    public bool ExigeTrocaSenha { get; private set; } = false;
    public bool DoisFatoresAtivo { get; private set; } = false;
    public string? ChaveSecreta2FA { get; private set; }

    protected Usuario() { }

    public Usuario(string nome, string email, string senhaHash, string departamento, PerfilUsuario perfil, string? ramal = null, bool exigeTrocaSenha = false)
    {
        Nome = nome;
        Email = email.Trim().ToLowerInvariant();
        SenhaHash = senhaHash;
        Departamento = departamento;
        Perfil = perfil;
        Ramal = ramal;
        ExigeTrocaSenha = exigeTrocaSenha;
    }

    public void AlterarPresenca(StatusPresenca novaPresenca) => Presenca = novaPresenca;

    public void DefinirNovaSenha(string novoHash, bool exigirTrocaNoProximoAcesso = false)
    {
        SenhaHash = novoHash;
        ExigeTrocaSenha = exigirTrocaNoProximoAcesso;
    }

    public void Preparar2FA(string chaveBase32)
    {
        ChaveSecreta2FA = chaveBase32;
        DoisFatoresAtivo = false;
    }

    public void ConfirmarAtivacao2FA()
    {
        if (string.IsNullOrWhiteSpace(ChaveSecreta2FA))
            throw new DomainException("ERR_2FA_NOT_CONFIGURED");
        DoisFatoresAtivo = true;
    }

    public void Desativar2FA()
    {
        DoisFatoresAtivo = false;
        ChaveSecreta2FA = null;
    }
}