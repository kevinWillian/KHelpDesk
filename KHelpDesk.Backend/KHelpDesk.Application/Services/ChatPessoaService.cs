using System.Security.Cryptography;
using KHelpDesk.Application.DTOs;
using KHelpDesk.Application.Security;
using KHelpDesk.Domain.Entities;
using KHelpDesk.Domain.Enums;
using KHelpDesk.Domain.Exceptions;
using KHelpDesk.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace KHelpDesk.Application.Services;

public class ChatPessoaService(AppDbContext context, AesEncryptionService aesService)
{
    public async Task<List<UsuarioDto>> ListarPessoasAsync(string? busca = null, bool incluirDadosSeguranca = false)
    {
        var query = context.Usuarios.AsNoTracking().Where(u => u.Ativo).AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            query = query.Where(u => u.Nome.ToLower().Contains(termo) || u.Email.ToLower().Contains(termo));
        }

        var usuarios = await query.OrderBy(u => u.Nome).ToListAsync();
        return usuarios.Select(u => AuthService.MapUsuario(u, incluirDadosSeguranca)).ToList();
    }

    public async Task<UsuarioDto> CriarUsuarioAsync(CriarUsuarioRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Nome) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            !request.Email.Contains('@') ||
            string.IsNullOrWhiteSpace(request.Departamento) ||
            !Enum.IsDefined(request.Perfil) ||
            request.Perfil == PerfilUsuario.Sistema)
        {
            throw new DomainException("ERR_INVALID_INPUT", 400);
        }

        AuthService.ValidarForcaSenha(request.Senha);
        var email = request.Email.Trim().ToLowerInvariant();

        if (await context.Usuarios.AnyAsync(u => u.Email == email))
            throw new DomainException("ERR_USER_EMAIL_EXISTS", 409);

        // Todo usuário criado pelo Admin exige troca de senha no 1º acesso
        var usuario = new Usuario(
            request.Nome.Trim(),
            email,
            AuthService.HashSenha(request.Senha),
            request.Departamento.Trim(),
            request.Perfil,
            request.Ramal?.Trim(),
            exigeTrocaSenha: true
        );

        context.Usuarios.Add(usuario);
        await context.SaveChangesAsync();
        return AuthService.MapUsuario(usuario);
    }

    public async Task<ResetarSenhaAdminResponse> ResetarSenhaUsuarioAsync(Guid usuarioAlvoId)
    {
        var usuario = await context.Usuarios.FindAsync(usuarioAlvoId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        var senhaTemporaria = GerarSenhaTemporariaForte();
        usuario.DefinirNovaSenha(AuthService.HashSenha(senhaTemporaria), exigirTrocaNoProximoAcesso: true);
        usuario.Desativar2FA(); // Reseta 2FA caso o usuário tenha perdido o celular

        await context.SaveChangesAsync();
        return new ResetarSenhaAdminResponse(senhaTemporaria);
    }

    public async Task AtualizarPresencaAsync(Guid usuarioId, StatusPresenca presenca)
    {
        if (!Enum.IsDefined(presenca))
            throw new DomainException("ERR_INVALID_INPUT", 400);

        var usuario = await context.Usuarios.FindAsync(usuarioId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);
        usuario.AlterarPresenca(presenca);
        await context.SaveChangesAsync();
    }

    public async Task<ConversaDto> AbrirOuObterConversaAsync(Guid usuarioLogadoId, Guid destinatarioId)
    {
        if (usuarioLogadoId == destinatarioId)
            throw new DomainException("ERR_CHAT_SELF_CONVERSATION", 400);

        var outroUsuario = await context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == destinatarioId && u.Ativo)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        var conversa = await context.ConversasDiretas
            .AsNoTracking()
            .Include(c => c.Mensagens).ThenInclude(m => m.Remetente)
            .FirstOrDefaultAsync(c =>
                (c.Usuario1Id == usuarioLogadoId && c.Usuario2Id == destinatarioId) ||
                (c.Usuario1Id == destinatarioId && c.Usuario2Id == usuarioLogadoId));

        if (conversa is null)
        {
            conversa = new ConversaDireta(usuarioLogadoId, destinatarioId);
            context.ConversasDiretas.Add(conversa);
            await context.SaveChangesAsync();
        }

        return new ConversaDto(
            conversa.Id,
            AuthService.MapUsuario(outroUsuario, incluirDadosSeguranca: false),
            conversa.UltimaAtualizacaoEm,
            conversa.Mensagens.OrderBy(m => m.EnviadaEm)
                .Select(m => MapMensagem(m, m.Remetente?.Nome ?? ""))
                .ToList()
        );
    }

    private static string GerarSenhaTemporariaForte()
    {
        const string maiusculas = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string minusculas = "abcdefghijkmnopqrstuvwxyz";
        const string digitos = "23456789";
        const string simbolos = "@#$%&*!";
        const string todos = maiusculas + minusculas + digitos + simbolos;

        var chars = new char[12];
        chars[0] = maiusculas[RandomNumberGenerator.GetInt32(maiusculas.Length)];
        chars[1] = minusculas[RandomNumberGenerator.GetInt32(minusculas.Length)];
        chars[2] = digitos[RandomNumberGenerator.GetInt32(digitos.Length)];
        chars[3] = simbolos[RandomNumberGenerator.GetInt32(simbolos.Length)];

        for (int i = 4; i < chars.Length; i++)
            chars[i] = todos[RandomNumberGenerator.GetInt32(todos.Length)];

        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }

    public async Task<MensagemChatDto> EnviarMensagemChatAsync(Guid conversaId, Guid remetenteId, string conteudo)
    {
        if (string.IsNullOrWhiteSpace(conteudo))
            throw new DomainException("ERR_INVALID_INPUT", 400);

        var conversa = await context.ConversasDiretas.FindAsync(conversaId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        var remetente = await context.Usuarios.FindAsync(remetenteId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        // Criptografa antes de salvar no PostgreSQL
        var cifrado = aesService.Criptografar(conteudo.Trim());
        var msg = conversa.EnviarMensagem(remetenteId, cifrado);

        context.MensagensDiretas.Add(msg);
        await context.SaveChangesAsync();

        return new MensagemChatDto(msg.Id, msg.RemetenteId, remetente.Nome, conteudo.Trim(), msg.Lida, false, msg.EnviadaEm);
    }

    public async Task ApagarMensagemChatAsync(Guid conversaId, Guid mensagemId, Guid solicitanteId)
    {
        var mensagem = await context.MensagensDiretas
            .FirstOrDefaultAsync(m => m.Id == mensagemId && m.ConversaId == conversaId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        mensagem.Apagar(solicitanteId);
        await context.SaveChangesAsync();
    }

    private MensagemChatDto MapMensagem(MensagemDireta m, string remetenteNome)
    {
        var conteudoVisivel = m.Excluida ? "" : aesService.Descriptografar(m.Conteudo);
        return new MensagemChatDto(m.Id, m.RemetenteId, remetenteNome, conteudoVisivel, m.Lida, m.Excluida, m.EnviadaEm);
    }

    public async Task MarcarComoLidaAsync(Guid conversaId, Guid usuarioId)
    {
        var naoLidas = await context.MensagensDiretas
            .Where(m => m.ConversaId == conversaId && m.RemetenteId != usuarioId && !m.Lida)
            .ToListAsync();

        if (naoLidas.Count > 0)
        {
            foreach (var m in naoLidas)
                m.MarcarComoLida();

            await context.SaveChangesAsync();
        }
    }
}