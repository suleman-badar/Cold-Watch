using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;

namespace ColdWatch.Application.Alerts.Interfaces;

public interface IAlertRepository
{
    Task<Alert?> GetByIdAsync(
        long alertId,
        CancellationToken ct = default);

    Task<Alert?> GetActiveByIdentityAsync(
        int roomId,
        int ruleId,
        WeatherReadingKind sourceType,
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
