using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Weather.Dtos;
using ColdWatch.Application.Weather.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Infrastructure.Weather;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ColdWatch.IntegrationTests;

public sealed class WeatherIngestionOutageTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RunOnceAsync_StillEvaluatesStaleRules_WhenProviderThrows()
    {
        var weatherRepo = new FakeWeatherRepository();
        var ruleEngine = new FakeRuleEvaluationService();

        var services = new ServiceCollection();
        services.AddScoped<IWeatherRepository>(_ => weatherRepo);
        services.AddScoped<IWeatherProviderClient>(_ => new FailingProviderClient());
        services.AddScoped<IRuleEvaluationService>(_ => ruleEngine);
        using var sp = services.BuildServiceProvider();

        var sut = new WeatherIngestionService(
            sp.GetRequiredService<IServiceScopeFactory>(),
            new FixedClock(Now),
            NullLogger<WeatherIngestionService>.Instance);

        var summary = await sut.RunOnceAsync();

        using (new AssertionScope())
        {
            summary.Failed.Should().Be(1);
            summary.Succeeded.Should().Be(0);
            weatherRepo.SavedFailureLocationIds.Should().ContainSingle().Which.Should().Be(1);
            ruleEngine.EvaluatedLocationIds.Should().ContainSingle().Which.Should().Be(1);
        }
    }

    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow => utcNow;
    }

    private sealed class FailingProviderClient : IWeatherProviderClient
    {
        public Task<ProviderWeather> GetAsync(decimal latitude, decimal longitude, CancellationToken ct = default) =>
            throw new HttpRequestException("Open-Meteo outage");
    }

    private sealed class FakeRuleEvaluationService : IRuleEvaluationService
    {
        public List<int> EvaluatedLocationIds { get; } = [];

        public Task EvaluateLocationWeatherAsync(int locationId, CancellationToken ct = default)
        {
            EvaluatedLocationIds.Add(locationId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeWeatherRepository : IWeatherRepository
    {
        public List<int> SavedFailureLocationIds { get; } = [];

        public Task<IReadOnlyList<CityToPoll>> GetCitiesWithRoomsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CityToPoll>>([new CityToPoll { Id = 1, Name = "Lahore", Latitude = 31.52m, Longitude = 74.35m }]);

        public Task SaveSuccessAsync(int locationId, DateTime fetchedAtUtc, ProviderWeather weather, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SaveFailureAsync(int locationId, DateTime fetchedAtUtc, string error, CancellationToken ct = default)
        {
            SavedFailureLocationIds.Add(locationId);
            return Task.CompletedTask;
        }

        public Task<bool> LocationExistsAsync(int locationId, CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task<DateTime?> GetLastSuccessAsync(int locationId, CancellationToken ct = default) =>
            Task.FromResult<DateTime?>(null);

        public Task<IReadOnlyList<WeatherReading>> GetLatestBatchAsync(int locationId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<WeatherReading>>([]);
    }
}
