using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Weather.Dtos;
using ColdWatch.Application.Weather.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ColdWatch.Infrastructure.Weather;

public sealed class WeatherIngestionService : IWeatherIngestionService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IClock _clock;
    private readonly ILogger<WeatherIngestionService> _logger;
    private readonly SemaphoreSlim _oneRunAtATime = new(1, 1);

    public WeatherIngestionService(
        IServiceScopeFactory scopes,
        IClock clock,
        ILogger<WeatherIngestionService> logger)
    {
        _scopes = scopes;
        _clock = clock;
        _logger = logger;
    }

    public async Task<IngestionSummary> RunOnceAsync(
        CancellationToken ct = default)
    {
        await _oneRunAtATime.WaitAsync(ct);

        try
        {
            using var scope = _scopes.CreateScope();

            var repository = scope.ServiceProvider
                .GetRequiredService<IWeatherRepository>();

            var cities = await repository.GetCitiesWithRoomsAsync(ct);

            var succeeded = 0;

            foreach (var city in cities)
            {
                try
                {
                    if (await IngestCityAsync(city, ct))
                        succeeded++;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    _logger.LogError(
                        ex,
                        "Ingestion failed for {City}",
                        city.Name);
                }
            }

            _logger.LogInformation(
                "Weather run finished: {Ok}/{Total} cities",
                succeeded,
                cities.Count);

            return new IngestionSummary(
                cities.Count,
                succeeded,
                cities.Count - succeeded);
        }
        finally
        {
            _oneRunAtATime.Release();
        }
    }

    private async Task<bool> IngestCityAsync(
        CityToPoll city,
        CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();

        var provider = scope.ServiceProvider
            .GetRequiredService<IWeatherProviderClient>();

        var repository = scope.ServiceProvider
            .GetRequiredService<IWeatherRepository>();

        ProviderWeather weather;

        try
        {
            weather = await provider.GetAsync(
                city.Latitude,
                city.Longitude,
                ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(
                ex,
                "Weather fetch failed for {City}",
                city.Name);

            await repository.SaveFailureAsync(
                city.Id,
                _clock.UtcNow.UtcDateTime,
                ex.Message,
                ct);

            var staleRules = scope.ServiceProvider
                .GetService<IRuleEvaluationService>();

            if (staleRules is not null)
                await staleRules.EvaluateLocationWeatherAsync(city.Id, ct);

            return false;
        }

        await repository.SaveSuccessAsync(
            city.Id,
            _clock.UtcNow.UtcDateTime,
            weather,
            ct);

        var rules = scope.ServiceProvider
            .GetService<IRuleEvaluationService>();

        if (rules is null)
        {
            _logger.LogWarning(
                "Rule engine not registered yet; skipped for {City}",
                city.Name);
        }
        else
        {
            await rules.EvaluateLocationWeatherAsync(city.Id, ct);
        }

        return true;
    }
}