using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class WeatherAndSecurityServiceExtensions
{
    public static IServiceCollection AddWeatherAndSecurity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Yahya registers OpenMeteoClient, WeatherIngestionWorker & Auth services here.
        return services;
    }
}
