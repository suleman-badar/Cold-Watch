using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class AlertRule
{
    public int RuleId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string RuleName { get; set; } = string.Empty;

    public int Version { get; set; } = 1;

    public RuleCondition Condition { get; set; }

    public RuleMetric? Metric { get; set; }

    public RuleOperator? Operator { get; set; }

    public decimal ThresholdMargin { get; set; }

    public int SustainedHours { get; set; }

    public int HorizonHours { get; set; }

    public RuleEvaluationSource EvaluationSource { get; set; }

    public AlertSeverity Severity { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
