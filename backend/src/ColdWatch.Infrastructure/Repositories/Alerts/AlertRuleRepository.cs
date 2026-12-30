
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using Dapper;

namespace ColdWatch.Infrastructure.Repositories.Alerts;

public sealed class AlertRuleRepository : IAlertRuleRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public AlertRuleRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    private const string SelectColumns = """
        id AS "RuleId",
        code AS "Code",
        rule_name AS "RuleName",
        version AS "Version",
        condition AS "Condition",
        metric AS "Metric",
        operator AS "Operator",
        threshold_margin AS "ThresholdMargin",
        sustained_hours AS "SustainedHours",
        horizon_hours AS "HorizonHours",
        CASE evaluation_source
            WHEN 'Observation' THEN 'Actual'
            ELSE evaluation_source
        END AS "EvaluationSource",
        severity AS "Severity",
        is_active AS "IsActive",
        created_at AS "CreatedAt",
        updated_at AS "UpdatedAt"
        """;

    public async Task<IReadOnlyList<AlertRule>> GetActiveRulesAsync(
        CancellationToken ct = default)
    {
        using var connection =
            await _connectionFactory.CreateOpenConnectionAsync(ct);

        var sql = $"""
            SELECT {SelectColumns}
            FROM alert_rule
            WHERE is_active = TRUE
            ORDER BY id;
            """;

        var command = new CommandDefinition(sql, cancellationToken: ct);
        var rules = await connection.QueryAsync<AlertRule>(command);

        return rules.AsList();
    }

    public async Task<AlertRule?> GetByIdAsync(
        int ruleId,
        CancellationToken ct = default)
    {
        using var connection =
            await _connectionFactory.CreateOpenConnectionAsync(ct);

        var sql = $"""
            SELECT {SelectColumns}
            FROM alert_rule
            WHERE id = @RuleId;
            """;

        var command = new CommandDefinition(
            sql,
            new { RuleId = ruleId },
            cancellationToken: ct);

        return await connection.QuerySingleOrDefaultAsync<AlertRule>(command);
    }

    public async Task CreateAsync(
        AlertRule rule,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rule);

        using var connection =
            await _connectionFactory.CreateOpenConnectionAsync(ct);

        var evaluationSource = rule.EvaluationSource switch
        {
            RuleEvaluationSource.Actual => "Observation",
            RuleEvaluationSource.Forecast => "Forecast",
            RuleEvaluationSource.Both => "Both",
            _ => throw new ArgumentException("Invalid evaluation source.")
        };

        const string sql = """
            INSERT INTO alert_rule
            (
                code, rule_name, version, condition, metric, operator,
                threshold_margin, sustained_hours, horizon_hours,
                evaluation_source, severity, is_active, created_at, updated_at
            )
            VALUES
            (
                @Code, @RuleName, @Version, @Condition, @Metric, @Operator,
                @ThresholdMargin, @SustainedHours, @HorizonHours,
                @EvaluationSource, @Severity, @IsActive, @CreatedAt, @UpdatedAt
            )
            RETURNING id;
            """;

        var parameters = new
        {
            rule.Code,
            rule.RuleName,
            rule.Version,
            Condition = rule.Condition.ToString(),
            Metric = rule.Metric?.ToString(),
            Operator = rule.Operator?.ToString(),
            rule.ThresholdMargin,
            rule.SustainedHours,
            rule.HorizonHours,
            EvaluationSource = evaluationSource,
            Severity = rule.Severity.ToString(),
            rule.IsActive,
            rule.CreatedAt,
            rule.UpdatedAt
        };

        var command = new CommandDefinition(
            sql, parameters, cancellationToken: ct);

        rule.RuleId = await connection.QuerySingleAsync<int>(command);
    }
}
