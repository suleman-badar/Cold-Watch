using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Alerts.Interfaces;

public interface IAlertRuleRepository
{
    Task<IReadOnlyList<AlertRule>> GetActiveRulesAsync(
        CancellationToken ct = default);

    Task<AlertRule?> GetByIdAsync(
        int ruleId,
        CancellationToken ct = default);

    Task CreateAsync(
        AlertRule rule,
        CancellationToken ct = default);
}
