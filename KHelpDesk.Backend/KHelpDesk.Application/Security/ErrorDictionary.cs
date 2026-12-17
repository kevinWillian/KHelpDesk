using KHelpDesk.Domain.Exceptions;

namespace KHelpDesk.Application.Security;

public record SafeErrorResponse(
    string Code,
    int HttpStatus,
    string TraceId
);

public static class ErrorDictionary
{
    public static (string Code, int HttpStatus) MapException(Exception ex)
    {
        return ex switch
        {
            DomainException dom => (dom.ErrorCode, dom.StatusCode),
            UnauthorizedAccessException => ("ERR_ACCESS_DENIED", 403),
            KeyNotFoundException => ("ERR_RESOURCE_NOT_FOUND", 404),
            ArgumentException => ("ERR_INVALID_INPUT", 400),
            InvalidOperationException => ("ERR_BUSINESS_RULE_VIOLATION", 400),
            _ => ("ERR_INTERNAL_UNEXPECTED", 500) // Nunca expõe detalhes de banco/infraestrutura
        };
    }
}