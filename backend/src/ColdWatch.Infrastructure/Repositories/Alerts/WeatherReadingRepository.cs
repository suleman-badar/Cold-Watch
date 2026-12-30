using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using Dapper;

namespace ColdWatch.Infrastructure.Repositories.Alerts;

public sealed class WeatherReadingRepository : IWeatherReadingRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public WeatherReadingRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    private const string SelectColumns = """
        wr.id AS "WeatherReadingId",
        wr.location_id AS "LocationId",
        wr.weather_fetch_id AS "WeatherFetchId",
        wr.applies_at AS "AppliesAt",
        wr.fetched_at AS "FetchedAt",
        wr.temperature_c AS "TemperatureC",
        wr.humidity_pct AS "HumidityPct",
        wr.kind AS "Kind"
        """;

    public async Task<IReadOnlyList<WeatherReading>> GetByLocationSinceAsync(
        int locationId,
        DateTimeOffset since,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                wr.id AS "WeatherReadingId",
                wr.location_id AS "LocationId",
                wr.weather_fetch_id AS "WeatherFetchId",
                wr.applies_at AS "AppliesAt",
                wr.fetched_at AS "FetchedAt",
                wr.temperature_c AS "TemperatureC",
                wr.humidity_pct AS "HumidityPct",
                wr.kind AS "Kind"
            FROM weather_reading wr
            INNER JOIN weather_fetch wf
                ON wf.id = wr.weather_fetch_id
            WHERE wr.location_id = @LocationId
              AND wr.fetched_at >= @Since
              AND wf.success = TRUE
            ORDER BY wr.applies_at ASC;
            """;

        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);

        var rows = await connection.QueryAsync<WeatherReading>(
            new CommandDefinition(
                sql,
                new { LocationId = locationId, Since = since },
                cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<DateTimeOffset?> GetLatestSuccessfulForecastFetchAtAsync(
        int locationId,
        DateTimeOffset after,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT MAX(wf.fetched_at)
            FROM weather_fetch wf
            WHERE wf.location_id = @LocationId
              AND wf.success = TRUE
              AND wf.fetched_at > @After
              AND EXISTS
              (
                  SELECT 1
                  FROM weather_reading wr
                  WHERE wr.weather_fetch_id = wf.id
                    AND wr.kind = 'Forecast'
              );
            """;

        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);

        return await connection.QuerySingleOrDefaultAsync<DateTimeOffset?>(
            new CommandDefinition(
                sql,
                new { LocationId = locationId, After = after },
                cancellationToken: ct));
    }

    public async Task<DateTimeOffset?> GetLatestSuccessfulObservationFetchAtAsync(
        int locationId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT MAX(wf.fetched_at)
            FROM weather_fetch wf
            WHERE wf.location_id = @LocationId
              AND wf.success = TRUE
              AND EXISTS
              (
                  SELECT 1
                  FROM weather_reading wr
                  WHERE wr.weather_fetch_id = wf.id
                    AND wr.kind = 'Observation'
              );
            """;

        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);

        return await connection.QuerySingleOrDefaultAsync<DateTimeOffset?>(
            new CommandDefinition(
                sql,
                new { LocationId = locationId },
                cancellationToken: ct));
    }

    public async Task<IReadOnlyList<WeatherReading>> GetLatestSuccessfulForecastReadingsAsync(
        int locationId,
        DateTimeOffset after,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                wr.id AS "WeatherReadingId",
                wr.location_id AS "LocationId",
                wr.weather_fetch_id AS "WeatherFetchId",
                wr.applies_at AS "AppliesAt",
                wr.fetched_at AS "FetchedAt",
                wr.temperature_c AS "TemperatureC",
                wr.humidity_pct AS "HumidityPct",
                wr.kind AS "Kind"
            FROM weather_reading wr
            INNER JOIN weather_fetch wf
                ON wf.id = wr.weather_fetch_id
            WHERE wr.location_id = @LocationId
              AND wr.kind = 'Forecast'
              AND wr.fetched_at > @After
              AND wf.success = TRUE
            ORDER BY wr.applies_at ASC;
            """;

        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);

        var rows = await connection.QueryAsync<WeatherReading>(
            new CommandDefinition(
                sql,
                new { LocationId = locationId, After = after },
                cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<WeatherReading?> GetByIdAsync(
        long weatherReadingId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                wr.id AS "WeatherReadingId",
                wr.location_id AS "LocationId",
                wr.weather_fetch_id AS "WeatherFetchId",
                wr.applies_at AS "AppliesAt",
                wr.fetched_at AS "FetchedAt",
                wr.temperature_c AS "TemperatureC",
                wr.humidity_pct AS "HumidityPct",
                wr.kind AS "Kind"
            FROM weather_reading wr
            WHERE wr.id = @WeatherReadingId;
            """;

        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);

        return await connection.QuerySingleOrDefaultAsync<WeatherReading>(
            new CommandDefinition(
                sql,
                new { WeatherReadingId = weatherReadingId },
                cancellationToken: ct));
    }
}
