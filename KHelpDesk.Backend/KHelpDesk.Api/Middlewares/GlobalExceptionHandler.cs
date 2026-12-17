using KHelpDesk.Application.Security;
using Microsoft.AspNetCore.Diagnostics;

namespace KHelpDesk.Api.Middlewares;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (code, status) = ErrorDictionary.MapException(exception);
        var traceId = httpContext.TraceIdentifier;

        // Log interno completo para o time de ops, sem jamais expor no JSON de resposta
        if (status >= 500)
            logger.LogError(exception, "Erro interno não tratado [Code={Code}, TraceId={TraceId}]", code, traceId);
        else
            logger.LogWarning("Falha controlada [Code={Code}, TraceId={TraceId}]", code, traceId);

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new SafeErrorResponse(code, status, traceId), cancellationToken);
        return true;
    }
}