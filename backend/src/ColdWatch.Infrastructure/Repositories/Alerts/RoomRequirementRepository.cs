using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using Dapper;

namespace ColdWatch.Infrastructure.Repositories.Alerts;

public sealed class RoomRequirementRepository : IRoomRequirementRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public RoomRequirementRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<RoomRequirement>> GetCurrentByLocationAsync(
        int locationId,
        CancellationToken ct = default)
    {
        using var connection =
            await _connectionFactory.CreateOpenConnectionAsync(ct);

        const string sql = """
            SELECT
                rr.id AS "RoomRequirementId",
                rr.room_id AS "RoomId",
                rr.min_temp_c AS "MinTempC",
                rr.max_temp_c AS "MaxTempC",
                rr.min_humidity AS "MinHumidity",
                rr.max_humidity AS "MaxHumidity",
                rr.ambient_min_c AS "AmbientMinC",
                rr.ambient_max_c AS "AmbientMaxC",
                rr.effective_from AS "EffectiveFrom"
            FROM room_requirement rr
            INNER JOIN storage_room sr ON sr.id = rr.room_id
            INNER JOIN location l ON l.id = sr.location_id
            WHERE sr.location_id = @LocationId
              AND rr.effective_from <=
                  (now() AT TIME ZONE l.iana_timezone)::date
              AND rr.effective_from = (
                  SELECT MAX(rr2.effective_from)
                  FROM room_requirement rr2
                  WHERE rr2.room_id = rr.room_id
                    AND rr2.effective_from <=
                        (now() AT TIME ZONE l.iana_timezone)::date
              )
            ORDER BY rr.room_id;
            """;

        var result = await connection.QueryAsync<RoomRequirement>(
            new CommandDefinition(
                sql,
                new { LocationId = locationId },
                cancellationToken: ct));

        return result.AsList();
    }
}
