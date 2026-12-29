namespace ColdWatch.Domain.Entities;

public class AlertAcknowledgement
{
    public int AcknowledgementId { get; set; }

    public int AlertId { get; set; }

    public int UserId { get; set; }

    public DateTimeOffset AcknowledgedAt { get; set; }

    public string? Note { get; set; }
}
