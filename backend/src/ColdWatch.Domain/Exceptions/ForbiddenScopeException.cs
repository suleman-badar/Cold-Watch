namespace ColdWatch.Domain.Exceptions;

public sealed class ForbiddenScopeException : Exception
{
    public ForbiddenScopeException(string message) : base(message) { }
}
