using KHelpDesk.Application.DTOs;
using KHelpDesk.Domain.Entities;
using KHelpDesk.Domain.Enums;
using KHelpDesk.Domain.Exceptions;
using KHelpDesk.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace KHelpDesk.Application.Services;

public class ChamadoService(AppDbContext context)
{
    private static readonly SemaphoreSlim NumeroChamadoLock = new(1, 1);

    public async Task<List<ChamadoResumoDto>> ListarAsync(StatusChamado? status, Guid usuarioId, PerfilUsuario perfil)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
            throw new DomainException("ERR_INVALID_INPUT", 400);

        var query = context.Chamados
            .AsNoTracking()
            .Include(c => c.Solicitante)
            .Include(c => c.TecnicoResponsavel)
            .AsQueryable();

        // Cliente enxerga apenas os próprios chamados
        if (perfil == PerfilUsuario.Cliente)
            query = query.Where(c => c.SolicitanteId == usuarioId);

        if (status.HasValue)
            query = query.Where(c => c.Status == status.Value);

        var lista = await query.OrderByDescending(c => c.CriadoEm).ToListAsync();

        return lista.Select(c => new ChamadoResumoDto(
            c.Id,
            c.Numero,
            c.Titulo,
            c.Categoria,
            c.Status,
            c.Prioridade,
            c.Solicitante.Nome,
            c.TecnicoResponsavel?.Nome,
            c.CriadoEm,
            c.PrazoResolucao,
            c.SlaEstourado
        )).ToList();
    }

    public async Task<ChamadoDetalheDto> ObterDetalheAsync(Guid id, Guid usuarioId, PerfilUsuario perfil)
    {
        var c = await context.Chamados
            .AsNoTracking()
            .Include(x => x.Solicitante)
            .Include(x => x.TecnicoResponsavel)
            .Include(x => x.Interacoes).ThenInclude(i => i.Autor)
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        // Proteção contra IDOR: Cliente não pode acessar chamado de outro solicitante
        if (perfil == PerfilUsuario.Cliente && c.SolicitanteId != usuarioId)
            throw new DomainException("ERR_ACCESS_DENIED", 403);

        // Clientes não visualizam notas internas da equipe técnica
        var interacoesVisiveis = perfil == PerfilUsuario.Cliente
            ? c.Interacoes.Where(i => !i.EhNotaInterna)
            : c.Interacoes;

        return new ChamadoDetalheDto(
            c.Id,
            c.Numero,
            c.Titulo,
            c.Descricao,
            c.Categoria,
            c.Status,
            c.Prioridade,
            AuthService.MapUsuario(c.Solicitante, incluirDadosSeguranca: false),
            c.TecnicoResponsavel is null ? null : AuthService.MapUsuario(c.TecnicoResponsavel, incluirDadosSeguranca: false),
            c.CriadoEm,
            c.PrazoPrimeiraResposta,
            c.PrazoResolucao,
            c.PrimeiraRespostaEm,
            c.ResolvidoEm,
            c.SlaEstourado,
            interacoesVisiveis.OrderBy(i => i.CriadoEm).Select(i => new InteracaoDto(
                i.Id,
                i.Autor?.Nome ?? "Sistema",
                i.Autor?.Perfil ?? PerfilUsuario.Sistema,
                i.Conteudo,
                i.EhNotaInterna,
                i.EhEventoSistema,
                i.CriadoEm
            )).ToList()
        );
    }

    public async Task<ChamadoDetalheDto> CriarAsync(CriarChamadoRequest request, Guid solicitanteId)
    {
        if (string.IsNullOrWhiteSpace(request.Titulo) ||
            string.IsNullOrWhiteSpace(request.Descricao) ||
            string.IsNullOrWhiteSpace(request.Categoria) ||
            !Enum.IsDefined(request.Prioridade))
        {
            throw new DomainException("ERR_INVALID_INPUT", 400);
        }

        Chamado chamado;
        await NumeroChamadoLock.WaitAsync();
        try
        {
            var proximoNumero = (await context.Chamados.MaxAsync(c => (int?)c.Numero) ?? 0) + 1;

            chamado = new Chamado(
                proximoNumero,
                request.Titulo.Trim(),
                request.Descricao.Trim(),
                request.Categoria.Trim(),
                request.Prioridade,
                solicitanteId
            );

            context.Chamados.Add(chamado);
            await context.SaveChangesAsync();
        }
        finally
        {
            NumeroChamadoLock.Release();
        }

        return await ObterDetalheAsync(chamado.Id, solicitanteId, PerfilUsuario.Admin);
    }

    public async Task MoverStatusAsync(Guid id, StatusChamado novoStatus, Guid atorId)
    {
        if (!Enum.IsDefined(novoStatus))
            throw new DomainException("ERR_INVALID_INPUT", 400);

        var chamado = await context.Chamados.FindAsync(id)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        var novaInteracao = chamado.MoverStatus(novoStatus, atorId);
        if (novaInteracao is not null)
        {
            context.InteracoesChamados.Add(novaInteracao);
            await context.SaveChangesAsync();
        }
    }

    public async Task AtribuirTecnicoAsync(Guid id, Guid tecnicoId, Guid atorId)
    {
        var chamado = await context.Chamados.FindAsync(id)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        var tecnicoValido = await context.Usuarios
            .AsNoTracking()
            .AnyAsync(u => u.Id == tecnicoId && u.Ativo &&
                (u.Perfil == PerfilUsuario.Tecnico || u.Perfil == PerfilUsuario.Admin));

        if (!tecnicoValido)
            throw new DomainException("ERR_INVALID_TECHNICIAN", 400);

        var novaInteracao = chamado.AtribuirTecnico(tecnicoId, atorId);
        context.InteracoesChamados.Add(novaInteracao);
        await context.SaveChangesAsync();
    }

    public async Task ResponderAsync(Guid chamadoId, NovaInteracaoRequest request, Guid autorId, bool ehEquipeSuporte)
    {
        if (string.IsNullOrWhiteSpace(request.Conteudo))
            throw new DomainException("ERR_INVALID_INPUT", 400);

        var chamado = await context.Chamados.FindAsync(chamadoId)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        // Proteção contra IDOR: Cliente só pode responder nos próprios chamados
        if (!ehEquipeSuporte && chamado.SolicitanteId != autorId)
            throw new DomainException("ERR_ACCESS_DENIED", 403);

        var notaInterna = ehEquipeSuporte && request.EhNotaInterna;
        var novasInteracoes = chamado.AdicionarMensagem(autorId, request.Conteudo.Trim(), notaInterna, ehEquipeSuporte);

        context.InteracoesChamados.AddRange(novasInteracoes);
        await context.SaveChangesAsync();
    }

    public async Task ExcluirAsync(Guid id)
    {
        var chamado = await context.Chamados
            .Include(c => c.Interacoes)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new DomainException("ERR_RESOURCE_NOT_FOUND", 404);

        context.InteracoesChamados.RemoveRange(chamado.Interacoes);
        context.Chamados.Remove(chamado);
        await context.SaveChangesAsync();
    }
}