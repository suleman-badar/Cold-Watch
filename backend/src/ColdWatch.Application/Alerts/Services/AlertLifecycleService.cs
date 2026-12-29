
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

    public AlertLifecycleService(
        IAlertRepository alertRepository,
        IUnitOfWork unitOfWork,
        IClock clock)
    {
        _alertRepository = alertRepository;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task AcknowledgeAlertAsync(
        int alertId,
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

        alert.State = AlertState.Acknowledged;
        alert.AcknowledgedAt = now;

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            await _alertRepository.AddAcknowledgementAsync(
                acknowledgement, ct);

            await _alertRepository.UpdateAsync(alert, ct);

            await _unitOfWork.CommitAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    public async Task ResolveAlertAsync(
        int alertId,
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

        alert.State = AlertState.Resolved;
        alert.ResolvedAt = _clock.UtcNow;
        alert.ResolutionReason = overrideReason;

        await _alertRepository.UpdateAsync(alert, ct);
    }
}
