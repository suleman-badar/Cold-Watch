using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Alerts.Interfaces;

public interface IAlertEventRepository
{
    Task AddAsync(
        AlertEvent alertEvent,
        CancellationToken ct = default);
}
