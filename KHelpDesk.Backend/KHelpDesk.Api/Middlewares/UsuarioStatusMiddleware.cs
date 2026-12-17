using KHelpDesk.Api.Extensions;
using KHelpDesk.Domain.Exceptions;
using KHelpDesk.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace KHelpDesk.Api.Middlewares;

public class UsuarioStatusMiddleware(RequestDelegate next)
{
    private const string RotaAlterarSenha = "/api/auth/alterar-senha";

    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var usuarioId = context.User.ObterUsuarioLogadoId();

            var status = await db.Usuarios
                .AsNoTracking()
                .Where(u => u.Id == usuarioId)
                .Select(u => new { u.Ativo, u.ExigeTrocaSenha })
                .FirstOrDefaultAsync(context.RequestAborted);

            if (status is null || !status.Ativo)
                throw new DomainException("ERR_AUTH_USER_INACTIVE", 401);

            if (status.ExigeTrocaSenha &&
                !context.Request.Path.Equals(RotaAlterarSenha, StringComparison.OrdinalIgnoreCase))
            {
                throw new DomainException("ERR_PASSWORD_CHANGE_REQUIRED", 403);
            }
        }

        await next(context);
    }
}
