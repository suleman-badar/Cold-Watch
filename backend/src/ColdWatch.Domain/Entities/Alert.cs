using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class Alert
{
    public long AlertId { get; set; }
    public int RoomId { get; set; }
    public int RuleId { get; set; }
    public int RuleVersion { get; set; }
    public long? WeatherReadingId { get; set; }
    public int? RoomRequirementId { get; set; }
    public WeatherReadingKind SourceType { get; set; }
    public AlertSeverity Severity { get; set; }
    public AlertState State { get; set; } = AlertState.Open;
    public decimal? ThresholdSnapshot { get; set; }
    public DateTimeOffset RaisedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? ResolutionReason { get; set; }

    // Anti-storm tracking
    public int RepeatCount { get; set; } = 1;
    public DateTimeOffset LastEvaluatedAt { get; set; }
    public string RuleSnapshot { get; set; } = "{}";
    public string StockSnapshot { get; set; } = "{}";
}
