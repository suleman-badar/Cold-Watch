using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;

namespace ColdWatch.Application.Alerts.Services;

public class AlertLifecycleService : IAlertLifecycleService
{
    private readonly IAlertRepository _alertRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IAlertEventRepository? _eventRepository;

    public AlertLifecycleService(
        IAlertRepository alertRepository,
        IUnitOfWork unitOfWork,
        IClock clock,
        IAlertEventRepository? eventRepository = null)
    {
        _alertRepository = alertRepository;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _eventRepository = eventRepository;
    }

    public async Task AcknowledgeAlertAsync(
        long alertId,
        int userId,
        string? note,
        CancellationToken ct = default)
    {
        if (userId <= 0)
            throw new DomainRuleViolationException("Invalid user ID.");

        var alert = await _alertRepository.GetByIdAsync(alertId, ct)
            ?? throw new NotFoundException($"Alert {alertId} not found.");

        if (alert.State != AlertState.Open)
            throw new DomainRuleViolationException(
                "Only open alerts can be acknowledged.");

        var now = _clock.UtcNow;

        var acknowledgement = new AlertAcknowledgement
        {
            AlertId = alertId,
            UserId = userId,
            AcknowledgedAt = now,
            Note = note
        };

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            await _alertRepository.AddAcknowledgementAsync(
                acknowledgement, ct);

            alert.State = AlertState.Acknowledged;
            await _alertRepository.UpdateAsync(alert, ct);

            if (_eventRepository is not null)
            {
                await _eventRepository.AddAsync(new AlertEvent
                {
                    AlertId = alertId,
                    EventType = AlertEventType.Acknowledged,
                    OccurredAt = now,
                    ActorUserId = userId,
                    Payload = System.Text.Json.JsonSerializer.Serialize(
                        new { note })
                }, ct);
            }

            await _unitOfWork.CommitAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    public async Task ResolveAlertAsync(
        long alertId,
        int userId,
        string? overrideReason,
        CancellationToken ct = default)
    {
        if (userId <= 0)
            throw new DomainRuleViolationException("Invalid user ID.");

        var alert = await _alertRepository.GetByIdAsync(alertId, ct)
            ?? throw new NotFoundException($"Alert {alertId} not found.");

        if (alert.State == AlertState.Resolved)
            throw new DomainRuleViolationException(
                "Alert is already resolved.");

        var now = _clock.UtcNow;

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            alert.State = AlertState.Resolved;
            alert.ResolvedAt = now;
            alert.ResolutionReason = overrideReason;

            await _alertRepository.UpdateAsync(alert, ct);

            if (_eventRepository is not null)
            {
                await _eventRepository.AddAsync(new AlertEvent
                {
                    AlertId = alertId,
                    EventType = AlertEventType.Resolved,
                    OccurredAt = now,
                    ActorUserId = userId,
                    Payload = System.Text.Json.JsonSerializer.Serialize(
                        new { reason = overrideReason })
                }, ct);
            }

            await _unitOfWork.CommitAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }
}
