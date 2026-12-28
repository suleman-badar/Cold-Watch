using ColdWatch.Domain.Enums;

namespace ColdWatch.Application.Common.Interfaces;

public interface ICurrentUserService
{
    int? UserId { get; }
    RoleType? Role { get; }
    bool IsAuthenticated { get; }
    IReadOnlyCollection<int> AllowedLocationIds { get; }
    IReadOnlyCollection<int> AllowedRoomIds { get; }

    bool HasAccessToLocation(int locationId);
    bool HasAccessToRoom(int locationId, int roomId);
}
