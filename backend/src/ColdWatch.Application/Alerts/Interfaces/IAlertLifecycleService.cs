namespace ColdWatch.Application.Alerts.Interfaces;

public interface IAlertLifecycleService
{
    Task AcknowledgeAlertAsync(long alertId, int userId, string? note, CancellationToken ct = default);
    Task ResolveAlertAsync(long alertId, int userId, string? overrideReason, CancellationToken ct = default);
}
