using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Alerts.Services;

public class AlertRuleService
{
    private readonly IAlertRuleRepository _repository;
    private readonly IClock _clock;

    public AlertRuleService(
        IAlertRuleRepository repository,
        IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task CreateRuleAsync(
        AlertRule rule,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (string.IsNullOrWhiteSpace(rule.RuleName))
            throw new ArgumentException("Rule name is required.");

        if (rule.Version < 1)
            throw new ArgumentException("Rule version must be at least 1.");

        if (!Enum.IsDefined(rule.Metric))
            throw new ArgumentException("Invalid rule metric.");

        if (!Enum.IsDefined(rule.Operator))
            throw new ArgumentException("Invalid rule operator.");

        if (!Enum.IsDefined(rule.Severity))
            throw new ArgumentException("Invalid alert severity.");

        if (!Enum.IsDefined(rule.EvaluationSource))
            throw new ArgumentException("Invalid evaluation source.");

        var now = _clock.UtcNow;

        rule.CreatedAt = now;
        rule.UpdatedAt = now;

        await _repository.CreateAsync(rule, ct);
    }

    public Task<IReadOnlyList<AlertRule>> GetActiveRulesAsync(
        CancellationToken ct = default)
    {
        return _repository.GetActiveRulesAsync(ct);
    }
}
