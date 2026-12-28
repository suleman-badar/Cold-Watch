namespace ColdWatch.Application.Alerts.Interfaces;

public interface IRuleEvaluationService
{
    Task EvaluateLocationWeatherAsync(int locationId, CancellationToken ct = default);
}
