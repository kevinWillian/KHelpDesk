namespace KHelpDesk.Domain.Exceptions;

public class DomainException(string errorCode, int statusCode = 400) : Exception(errorCode)
{
    public string ErrorCode { get; } = errorCode;
    public int StatusCode { get; } = statusCode;
}