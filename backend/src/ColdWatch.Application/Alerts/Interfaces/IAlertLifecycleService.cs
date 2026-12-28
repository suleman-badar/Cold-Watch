namespace ColdWatch.Application.Alerts.Interfaces;

public interface IAlertLifecycleService
{
    Task AcknowledgeAlertAsync(int alertId, int userId, string? note, CancellationToken ct = default);
    Task ResolveAlertAsync(int alertId, int userId, string? overrideReason, CancellationToken ct = default);
}
