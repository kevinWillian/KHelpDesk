using System.Security.Claims;
using KHelpDesk.Domain.Enums;
using KHelpDesk.Domain.Exceptions;

namespace KHelpDesk.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static Guid ObterUsuarioLogadoId(this ClaimsPrincipal user)
    {
        var claim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(claim, out var id))
            throw new DomainException("ERR_AUTH_INVALID_TOKEN", 401);

        return id;
    }

    public static PerfilUsuario ObterPerfilLogado(this ClaimsPrincipal user)
    {
        var claim = user.FindFirstValue(ClaimTypes.Role);
        if (!Enum.TryParse<PerfilUsuario>(claim, out var perfil) || !Enum.IsDefined(perfil))
            throw new DomainException("ERR_AUTH_INVALID_TOKEN", 401);

        return perfil;
    }
}
