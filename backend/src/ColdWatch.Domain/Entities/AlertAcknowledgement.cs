namespace ColdWatch.Domain.Entities;

public class AlertAcknowledgement
{
    public long AcknowledgementId { get; set; }
    public long AlertId { get; set; }
    public int UserId { get; set; }
    public DateTimeOffset AcknowledgedAt { get; set; }
    public string? Note { get; set; }
}
