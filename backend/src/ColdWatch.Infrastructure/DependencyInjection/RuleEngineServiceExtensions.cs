using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Infrastructure.Repositories.Alerts;
using Microsoft.Extensions.DependencyInjection;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class RuleEngineServiceExtensions
{
    public static IServiceCollection AddRuleEngine(this IServiceCollection services)
    {
        services.AddScoped<IAlertRuleRepository, AlertRuleRepository>();
        services.AddScoped<IAlertRepository, AlertRepository>();
        services.AddScoped<IAlertEventRepository, AlertEventRepository>();
        services.AddScoped<IAlertLifecycleService, AlertLifecycleService>();
        services.AddScoped<IWeatherReadingRepository, WeatherReadingRepository>();
        services.AddScoped<IRoomRequirementRepository, RoomRequirementRepository>();
        services.AddScoped<AlertRuleService>();
        services.AddScoped<IRuleEvaluationService, RuleEvaluationService>();

        return services;
    }
}


