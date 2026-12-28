using Microsoft.Extensions.DependencyInjection;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class RuleEngineServiceExtensions
{
    public static IServiceCollection AddRuleEngine(this IServiceCollection services)
    {
        // Rabbia registers AlertRule, RuleEvaluation & Lifecycle services/repos here.
        return services;
    }
}
