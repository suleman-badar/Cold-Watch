using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Alerts.Interfaces;

public interface IRoomRequirementRepository
{
    Task<IReadOnlyList<RoomRequirement>> GetCurrentByLocationAsync(
        int locationId,
        CancellationToken ct = default);
}
