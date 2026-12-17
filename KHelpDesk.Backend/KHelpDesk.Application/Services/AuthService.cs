using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using KHelpDesk.Application.DTOs;
using KHelpDesk.Application.Security;
using KHelpDesk.Domain.Entities;
using KHelpDesk.Domain.Exceptions;
using KHelpDesk.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace KHelpDesk.Application.Services;

public class AuthService(AppDbContext context, IConfiguration config, TotpService totpService, AesEncryptionService aesService)
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Senha))
            throw new DomainException("ERR_AUTH_INVALID_CREDENTIALS", 401);

        var emailNormalizado = request.Email.Trim().ToLowerInvariant();
        var usuario = await context.Usuarios
            .FirstOrDefaultAsync(u => u.Email == emailNormalizado && u.Ativo);

        if (usuario is null || !VerificarSenha(request.Senha, usuario.SenhaHash))
            throw new DomainException("ERR_AUTH_INVALID_CREDENTIALS", 401);

        // Se o usuário ativou 2FA, exige o código de 6 dígitos
        if (usuario.DoisFatoresAtivo)
        {
            if (string.IsNullOrWhiteSpace(request.Codigo2FA))
                throw new DomainException("ERR_2FA_REQUIRED", 403);

            var chave2FA = aesService.Descriptografar(usuario.ChaveSecreta2FA!);
            if (!totpService.ValidarCodigo(chave2FA, request.Codigo2FA))
                throw new DomainException("ERR_2FA_INVALID_CODE", 401);
        }

        var token = GerarTokenJwt(usuario);
        return new AuthResponse(token, MapUsuario(usuario));
    }

    public async Task AlterarPropriaSenhaAsync(Guid usuarioId, AlterarSenhaRequest request)
    {
        ValidarForcaSenha(request.NovaSenha);

        var usuario = await context.Usuarios.FindAsync(usuarioId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        if (!VerificarSenha(request.SenhaAtual, usuario.SenhaHash))
            throw new DomainException("ERR_AUTH_CURRENT_PASSWORD_WRONG", 400);

        if (request.SenhaAtual == request.NovaSenha)
            throw new DomainException("ERR_AUTH_SAME_PASSWORD", 400);

        usuario.DefinirNovaSenha(HashSenha(request.NovaSenha), exigirTrocaNoProximoAcesso: false);
        await context.SaveChangesAsync();
    }

    public async Task<Setup2FAResponse> IniciarConfiguracao2FAAsync(Guid usuarioId)
    {
        var usuario = await context.Usuarios.FindAsync(usuarioId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        if (usuario.DoisFatoresAtivo)
            throw new DomainException("ERR_2FA_ALREADY_ACTIVE", 409);

        var chave = totpService.GerarChaveSecretaBase32();
        usuario.Preparar2FA(aesService.Criptografar(chave));
        await context.SaveChangesAsync();

        var uri = totpService.GerarOtpAuthUri(usuario.Email, chave);
        return new Setup2FAResponse(chave, uri);
    }

    public async Task Confirmar2FAAsync(Guid usuarioId, string codigo)
    {
        var usuario = await context.Usuarios.FindAsync(usuarioId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        if (string.IsNullOrWhiteSpace(usuario.ChaveSecreta2FA))
            throw new DomainException("ERR_2FA_NOT_CONFIGURED", 400);

        var chave2FA = aesService.Descriptografar(usuario.ChaveSecreta2FA);
        if (!totpService.ValidarCodigo(chave2FA, codigo))
            throw new DomainException("ERR_2FA_INVALID_CODE", 401);

        usuario.ConfirmarAtivacao2FA();
        await context.SaveChangesAsync();
    }

    public async Task Desativar2FAAsync(Guid usuarioId, string senhaAtual)
    {
        var usuario = await context.Usuarios.FindAsync(usuarioId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        if (!VerificarSenha(senhaAtual, usuario.SenhaHash))
            throw new DomainException("ERR_AUTH_CURRENT_PASSWORD_WRONG", 401);

        usuario.Desativar2FA();
        await context.SaveChangesAsync();
    }

    public static void ValidarForcaSenha(string senha)
    {
        if (string.IsNullOrWhiteSpace(senha) || senha.Length < 8 ||
            !senha.Any(char.IsLetter) || !senha.Any(char.IsDigit))
        {
            throw new DomainException("ERR_PASSWORD_TOO_WEAK", 400);
        }
    }

    public static string HashSenha(string senha) => BCrypt.Net.BCrypt.HashPassword(senha, workFactor: 11);

    public static bool VerificarSenha(string senha, string hash)
    {
        // Suporta hashes BCrypt novos e migra suavemente caso exista hash legado no banco
        if (hash.StartsWith("$2"))
            return BCrypt.Net.BCrypt.Verify(senha, hash);
        return false;
    }

    private string GerarTokenJwt(Usuario usuario)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.Nome),
            new Claim(ClaimTypes.Email, usuario.Email),
            new Claim(ClaimTypes.Role, usuario.Perfil.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static UsuarioDto MapUsuario(Usuario u, bool incluirDadosSeguranca = true) =>
        new(
            u.Id,
            u.Nome,
            u.Email,
            u.Departamento,
            u.Ramal,
            u.Perfil,
            u.Presenca,
            incluirDadosSeguranca && u.ExigeTrocaSenha,
            incluirDadosSeguranca && u.DoisFatoresAtivo
        );
}