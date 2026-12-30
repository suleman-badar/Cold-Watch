
using ColdWatch.Application.Alerts.Exceptions;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using Dapper;

namespace ColdWatch.Infrastructure.Repositories.Alerts;

public sealed class AlertRepository : IAlertRepository
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IUnitOfWork _unitOfWork;

    public AlertRepository(IDbConnectionFactory connectionFactory, IUnitOfWork unitOfWork)
    {
        _connectionFactory = connectionFactory;
        _unitOfWork = unitOfWork;
    }

    private const string SelectColumns = """
        id AS "AlertId",
        room_id AS "RoomId",
        rule_id AS "RuleId",
        COALESCE(rule_version, 0) AS "RuleVersion",
        weather_reading_id AS "WeatherReadingId",
        room_requirement_id AS "RoomRequirementId",
        source_type AS "SourceType",
        severity AS "Severity",
        state AS "State",
        threshold_snapshot AS "ThresholdSnapshot",
        raised_at AS "RaisedAt",
        resolved_at AS "ResolvedAt",
        resolution_reason AS "ResolutionReason",
        repeat_count AS "RepeatCount",
        last_evaluated_at AS "LastEvaluatedAt",
        rule_snapshot::text AS "RuleSnapshot",
        stock_snapshot::text AS "StockSnapshot"
        """;

    public async Task<Alert?> GetByIdAsync(long alertId, CancellationToken ct = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        var sql = $"SELECT {SelectColumns} FROM alert WHERE id = @AlertId;";

        return await connection.QuerySingleOrDefaultAsync<Alert>(
            new CommandDefinition(sql, new { AlertId = alertId }, cancellationToken: ct));
    }

    public async Task<Alert?> GetActiveByIdentityAsync(
        int roomId, int ruleId, WeatherReadingKind sourceType, CancellationToken ct = default)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);

        var sql = $"""
            SELECT {SelectColumns}
            FROM alert
            WHERE room_id = @RoomId
              AND rule_id = @RuleId
              AND source_type = @SourceType
              AND state IN ('Open', 'Acknowledged')
            LIMIT 1;
            """;

        return await connection.QuerySingleOrDefaultAsync<Alert>(
            new CommandDefinition(sql, new
            {
                RoomId = roomId,
                RuleId = ruleId,
                SourceType = sourceType.ToString()
            }, cancellationToken: ct));
    }


public async Task CreateAsync(Alert alert, CancellationToken ct = default)
{
    ArgumentNullException.ThrowIfNull(alert);

    const string sql = """
        INSERT INTO alert
        (
            room_id, rule_id, source_type, severity, state,
            raised_at, resolved_at, resolution_reason,
            weather_reading_id, room_requirement_id,
            threshold_snapshot, rule_version, repeat_count,
            last_evaluated_at, rule_snapshot, stock_snapshot
        )
        VALUES
        (
            @RoomId, @RuleId, @SourceType, @Severity, @State,
            @RaisedAt, @ResolvedAt, @ResolutionReason,
            @WeatherReadingId, @RoomRequirementId,
            @ThresholdSnapshot, @RuleVersion, @RepeatCount,
            @LastEvaluatedAt, CAST(@RuleSnapshot AS jsonb),
            CAST(@StockSnapshot AS jsonb)
        )
        RETURNING id;
        """;

    try
    {
        alert.AlertId = await _unitOfWork.Connection.QuerySingleAsync<long>(
            new CommandDefinition(sql, new
            {
                alert.RoomId,
                alert.RuleId,
                SourceType = alert.SourceType.ToString(),
                Severity = alert.Severity.ToString(),
                State = alert.State.ToString(),
                alert.RaisedAt,
                alert.ResolvedAt,
                alert.ResolutionReason,
                alert.WeatherReadingId,
                alert.RoomRequirementId,
                alert.ThresholdSnapshot,
                alert.RuleVersion,
                alert.RepeatCount,
                LastEvaluatedAt = alert.LastEvaluatedAt == default
                    ? alert.RaisedAt
                    : alert.LastEvaluatedAt,
                alert.RuleSnapshot,
                alert.StockSnapshot
            }, transaction: _unitOfWork.Transaction, cancellationToken: ct));
    }
    catch (Npgsql.PostgresException ex)
        when (ex.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation &&
              ex.ConstraintName == "ux_alert_active")
    {
        throw new AlertAlreadyActiveException();
    }
}


    public async Task UpdateAsync(Alert alert, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(alert);

        const string sql = """
            UPDATE alert
            SET state = @State,
                resolved_at = @ResolvedAt,
                resolution_reason = @ResolutionReason,
                repeat_count = @RepeatCount,
                last_evaluated_at = @LastEvaluatedAt,
                rule_snapshot = CAST(@RuleSnapshot AS jsonb),
                stock_snapshot = CAST(@StockSnapshot AS jsonb),
                updated_at = @UpdatedAt
            WHERE id = @AlertId;
            """;

        await _unitOfWork.Connection.ExecuteAsync(
            new CommandDefinition(sql, new
            {
                AlertId = alert.AlertId,
                State = alert.State.ToString(),
                alert.ResolvedAt,
                alert.ResolutionReason,
                alert.RepeatCount,
                alert.LastEvaluatedAt,
                alert.RuleSnapshot,
                alert.StockSnapshot,
                UpdatedAt = DateTimeOffset.UtcNow
            }, transaction: _unitOfWork.Transaction, cancellationToken: ct));
    }

    public async Task AddAcknowledgementAsync(
        AlertAcknowledgement acknowledgement, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(acknowledgement);

        const string sql = """
            INSERT INTO alert_acknowledgement
                (alert_id, user_id, acknowledged_at, note)
            VALUES
                (@AlertId, @UserId, @AcknowledgedAt, @Note)
            RETURNING id;
            """;

        acknowledgement.AcknowledgementId =
            await _unitOfWork.Connection.QuerySingleAsync<long>(
                new CommandDefinition(sql, acknowledgement,
                    transaction: _unitOfWork.Transaction, cancellationToken: ct));
    }
}
