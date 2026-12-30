using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;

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

        if (string.IsNullOrWhiteSpace(rule.Code))
            throw new ArgumentException("Rule code is required.");

        if (string.IsNullOrWhiteSpace(rule.RuleName))
            throw new ArgumentException("Rule name is required.");

        if (rule.Version < 1)
            throw new ArgumentException("Rule version must be at least 1.");

        if (!Enum.IsDefined(rule.Condition))
            throw new ArgumentException("Invalid rule condition.");

        if (rule.Condition == RuleCondition.StaleData)
        {
            if (rule.Metric.HasValue || rule.Operator.HasValue)
                throw new ArgumentException("StaleData rules cannot define a metric or operator.");
        }
        else
        {
            if (!rule.Metric.HasValue || !Enum.IsDefined(rule.Metric.Value))
                throw new ArgumentException("Invalid rule metric.");

            if (!rule.Operator.HasValue || !Enum.IsDefined(rule.Operator.Value))
                throw new ArgumentException("Invalid rule operator.");
        }

        if (rule.SustainedHours <= 0)
            throw new ArgumentException("Sustained hours must be greater than zero.");

        if (rule.HorizonHours <= 0)
            throw new ArgumentException("Horizon hours must be greater than zero.");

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
