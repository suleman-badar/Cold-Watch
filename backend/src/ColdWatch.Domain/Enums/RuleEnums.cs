namespace ColdWatch.Domain.Enums;

public enum RuleCondition
{
    Heat,
    Cold,
    HumidHigh,
    HumidLow,
    StaleData
}

public enum RuleEvaluationSource
{
    Forecast,
    Actual,
    Both
}

public enum RuleMetric
{
    Temperature,
    Humidity
}

public enum RuleOperator
{
    GreaterThan,
    GreaterThanOrEqual,
    LessThan,
    LessThanOrEqual
}
