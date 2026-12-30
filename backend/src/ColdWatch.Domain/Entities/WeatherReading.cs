using ColdWatch.Domain.Enums;

namespace ColdWatch.Domain.Entities;

public class WeatherReading
{
    public long WeatherReadingId { get; set; }
    public int LocationId { get; set; }
    public long? WeatherFetchId { get; set; }
    public DateTimeOffset AppliesAt { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public decimal TemperatureC { get; set; }
    public decimal HumidityPct { get; set; }
    public WeatherReadingKind Kind { get; set; }
}
