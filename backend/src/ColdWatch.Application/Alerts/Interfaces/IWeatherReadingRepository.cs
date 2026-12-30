using ColdWatch.Domain.Entities;

namespace ColdWatch.Application.Alerts.Interfaces;

public interface IWeatherReadingRepository
{
    Task<IReadOnlyList<WeatherReading>> GetByLocationSinceAsync(
        int locationId,
        DateTimeOffset since,
        CancellationToken ct = default);

    Task<DateTimeOffset?> GetLatestSuccessfulForecastFetchAtAsync(
        int locationId,
        DateTimeOffset after,
        CancellationToken ct = default);

   Task<DateTimeOffset?> GetLatestSuccessfulObservationFetchAtAsync(
       int locationId,
       CancellationToken ct = default);

    Task<IReadOnlyList<WeatherReading>> GetLatestSuccessfulForecastReadingsAsync(
        int locationId,
        DateTimeOffset after,
        CancellationToken ct = default);

    Task<WeatherReading?> GetByIdAsync(
        long weatherReadingId,
        CancellationToken ct = default);
}
