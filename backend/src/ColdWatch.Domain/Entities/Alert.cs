using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class Alert
{
    public int AlertId { get; set; }

    public int RoomId { get; set; }

    public string ConditionKey { get; set; } = string.Empty;

    public int RuleId { get; set; }

    public int RuleVersion { get; set; }

    public int WeatherReadingId { get; set; }

    public int RequirementVersion { get; set; }

    public WeatherReadingKind SourceType { get; set; }

    public AlertSeverity Severity { get; set; }

    public AlertState State { get; set; } = AlertState.Open;

    public decimal TriggerThreshold { get; set; }

    public DateTimeOffset RaisedAt { get; set; }

    public DateTimeOffset? AcknowledgedAt { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }

    public string? ResolutionReason { get; set; }
}
