using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Alerts.Interfaces;

public interface IAlertRepository
{
    Task<Alert?> GetByIdAsync(
        int alertId,
        CancellationToken ct = default);

    Task<Alert?> GetActiveByIdentityAsync(
        int roomId,
        string conditionKey,
        CancellationToken ct = default);

    Task CreateAsync(
        Alert alert,
        CancellationToken ct = default);

    Task UpdateAsync(
        Alert alert,
        CancellationToken ct = default);

    Task AddAcknowledgementAsync(
        AlertAcknowledgement acknowledgement,
        CancellationToken ct = default);
}
