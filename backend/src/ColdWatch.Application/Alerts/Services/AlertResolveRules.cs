namespace ColdWatch.Application.Alerts.Services;

/// <summary>Piece 7: "The API refuses if the latest reading is still out of range."</summary>
public static class AlertResolveRules
{
    public static bool IsStillOutOfRange(
        string condition,
        decimal thresholdMargin,
        decimal? ambientMinC,
        decimal? ambientMaxC,
        decimal? latestTemperatureC,
        decimal? minHumidity = null,
        decimal? maxHumidity = null,
        decimal? latestHumidityPct = null)
    {
        return condition switch
        {
            "Heat" when ambientMaxC is not null && latestTemperatureC is not null =>
                latestTemperatureC >= ambientMaxC - thresholdMargin,

            "Cold" when ambientMinC is not null && latestTemperatureC is not null =>
                latestTemperatureC <= ambientMinC + thresholdMargin,

            "HumidHigh" when maxHumidity is not null && latestHumidityPct is not null =>
                latestHumidityPct >= maxHumidity + thresholdMargin,

            "HumidLow" when minHumidity is not null && latestHumidityPct is not null =>
                latestHumidityPct <= minHumidity - thresholdMargin,

            _ => false
        };
    }
}
