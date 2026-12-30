using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class AlertEvent
{
    public long EventId { get; set; }
    public long AlertId { get; set; }
    public AlertEventType EventType { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public int? ActorUserId { get; set; }
    public string Payload { get; set; } = "{}";
}
