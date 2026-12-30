
namespace ColdWatch.Application.Alerts.Exceptions;

public sealed class AlertAlreadyActiveException : Exception
{
    public AlertAlreadyActiveException()
        : base("An active alert already exists for this room, rule and source.")
    {
    }
}
