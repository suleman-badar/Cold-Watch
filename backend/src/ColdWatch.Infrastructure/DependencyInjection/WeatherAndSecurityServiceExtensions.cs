using ColdWatch.Application.Auth.Interfaces;
using ColdWatch.Application.Weather.Interfaces;
using ColdWatch.Infrastructure.Auth;
using ColdWatch.Infrastructure.Repositories.Weather;
using ColdWatch.Infrastructure.Weather;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Auth.Services;
using ColdWatch.Infrastructure.Repositories.Alerts;
using ColdWatch.Infrastructure.Repositories.Auth;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class WeatherAndSecurityServiceExtensions
{
    public static IServiceCollection AddWeatherAndSecurity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        // Piece 7: login, users and alert delivery
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<IAlertQueryRepository, AlertQueryRepository>();
        services.AddScoped<AlertQueryService>();

        services.Configure<WeatherWorkerOptions>(
            configuration.GetSection("WeatherWorker"));

        services.AddScoped<IWeatherRepository, WeatherRepository>();

        services.AddHttpClient<IWeatherProviderClient, OpenMeteoClient>()
            .AddResilienceHandler("open-meteo", pipeline =>
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 3,
                    Delay = TimeSpan.FromSeconds(2),
                    BackoffType = DelayBackoffType.Exponential
                });

                pipeline.AddCircuitBreaker(
                    new HttpCircuitBreakerStrategyOptions
                    {
                        FailureRatio = 0.5,
                        SamplingDuration = TimeSpan.FromSeconds(30),
                        MinimumThroughput = 5,
                        BreakDuration = TimeSpan.FromMinutes(5)
                    });

                pipeline.AddTimeout(TimeSpan.FromSeconds(10));
            });

        services.AddSingleton<IWeatherIngestionService, WeatherIngestionService>();
        services.AddHostedService<WeatherIngestionWorker>();

        return services;
    }
}
