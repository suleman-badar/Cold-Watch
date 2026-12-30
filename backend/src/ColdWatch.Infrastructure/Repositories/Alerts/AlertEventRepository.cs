using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using Dapper;

namespace ColdWatch.Infrastructure.Repositories.Alerts;

public sealed class AlertEventRepository : IAlertEventRepository
{
    private readonly IUnitOfWork _unitOfWork;

    public AlertEventRepository(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task AddAsync(
        AlertEvent alertEvent,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(alertEvent);

        const string sql = """
            INSERT INTO alert_event
            (
                alert_id,
                event_type,
                occurred_at,
                actor_user_id,
                payload
            )
            VALUES
            (
                @AlertId,
                @EventType,
                @OccurredAt,
                @ActorUserId,
                CAST(@Payload AS jsonb)
            )
            RETURNING id;
            """;

        alertEvent.EventId =
            await _unitOfWork.Connection.QuerySingleAsync<long>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        alertEvent.AlertId,
                        EventType = alertEvent.EventType.ToString(),
                        alertEvent.OccurredAt,
                        alertEvent.ActorUserId,
                        alertEvent.Payload
                    },
                    transaction: _unitOfWork.Transaction,
                    cancellationToken: ct));
    }
}
