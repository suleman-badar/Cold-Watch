namespace ColdWatch.Domain.Enums;

public enum AlertEventType
{
    Raised,
    Repeated,
    Escalated,
    Acknowledged,
    Resolved
}

public enum AlertSeverity
{
    Warning,
    Critical
}

public enum AlertState
{
    Open,
    Acknowledged,
    Resolved
}
