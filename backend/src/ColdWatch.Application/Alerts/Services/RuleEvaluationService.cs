
using ColdWatch.Application.Alerts.Exceptions;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Stock.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;

namespace ColdWatch.Application.Alerts.Services;

public sealed class RuleEvaluationService : IRuleEvaluationService
{
    private static readonly TimeSpan CurrentWeatherMaxAge =
        TimeSpan.FromHours(2);

    private static readonly TimeSpan ForecastMaxAge =
        TimeSpan.FromHours(6);

    private const decimal TemperatureHysteresisC = 1m;
    private const decimal HumidityHysteresisPct = 2m;

    private readonly IAlertRuleRepository _rules;
    private readonly IWeatherReadingRepository _readings;
    private readonly IRoomRequirementRepository _requirements;
    private readonly IAlertRepository _alerts;
    private readonly IClock _clock;
    private readonly IUnitOfWork? _unitOfWork;
    private readonly IAlertEventRepository? _eventRepository;
    private readonly IStockMovementRepository? _stockRepository;

    public RuleEvaluationService(
        IAlertRuleRepository rules,
        IWeatherReadingRepository readings,
        IRoomRequirementRepository requirements,
        IAlertRepository alerts,
        IClock clock,
        IUnitOfWork? unitOfWork = null,
        IAlertEventRepository? eventRepository = null,
        IStockMovementRepository? stockRepository = null)
    {
        _rules = rules;
        _readings = readings;
        _requirements = requirements;
        _alerts = alerts;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _eventRepository = eventRepository;
        _stockRepository = stockRepository;
    }

    public async Task EvaluateLocationWeatherAsync(
        int locationId,
        CancellationToken ct = default)
    {
        if (locationId <= 0)
            throw new ArgumentException("Invalid location ID.");

        var now = _clock.UtcNow;
        var rules = await _rules.GetActiveRulesAsync(ct);
        var rooms = await _requirements.GetCurrentByLocationAsync(locationId, ct);

        if (rooms.Count == 0 || rules.Count == 0)
            return;

        var maximumLookback = rules
            .Where(r => r.Condition is RuleCondition.Heat or RuleCondition.Cold or RuleCondition.HumidHigh or RuleCondition.HumidLow)
            .Select(r => Math.Max(r.HorizonHours, r.SustainedHours))
            .DefaultIfEmpty(48)
            .Max();

        var readings = await _readings.GetByLocationSinceAsync(
            locationId,
            now.AddHours(-maximumLookback),
            ct);

        foreach (var room in rooms)
        {
            foreach (var rule in rules)
            {
                if (rule.Condition == RuleCondition.StaleData)
                {
                    await EvaluateStaleDataAsync(
                        room,
                        rule,
                        locationId,
                        now,
                        ct);

                    continue;
                }

                if (rule.Condition is not (RuleCondition.Heat or RuleCondition.Cold or RuleCondition.HumidHigh or RuleCondition.HumidLow))
                    continue;

                var threshold = rule.Condition switch
                {
                    RuleCondition.Heat => room.AmbientMaxC - rule.ThresholdMargin,
                    RuleCondition.Cold => room.AmbientMinC + rule.ThresholdMargin,
                    RuleCondition.HumidHigh => room.MaxHumidity + rule.ThresholdMargin,
                    RuleCondition.HumidLow => room.MinHumidity - rule.ThresholdMargin,
                    _ => 0m
                };

                var sourceKinds = rule.EvaluationSource switch
                {
                    RuleEvaluationSource.Actual =>
                        new[] { WeatherReadingKind.Observation },

                    RuleEvaluationSource.Forecast =>
                        new[] { WeatherReadingKind.Forecast },

                    RuleEvaluationSource.Both =>
                        new[]
                        {
                            WeatherReadingKind.Observation,
                            WeatherReadingKind.Forecast
                        },

                    _ => Array.Empty<WeatherReadingKind>()
                };

                foreach (var source in sourceKinds)
                {
                    var active = await _alerts.GetActiveByIdentityAsync(
                        room.RoomId,
                        rule.RuleId,
                        source,
                        ct);

                    if (source == WeatherReadingKind.Forecast && active is not null)
                    {
                        var expired = await TryExpireForecastAsync(
                            active,
                            now,
                            ct);

                        if (expired)
                            continue;

                        var invalidated = await TryInvalidateForecastAsync(
                            active,
                            rule,
                            threshold,
                            locationId,
                            now,
                            ct);

                        if (invalidated)
                            continue;
                    }

                    // Keep safe readings too, because they reset a danger period.
                    var maximumAge = source switch
		    {
   			 WeatherReadingKind.Observation => CurrentWeatherMaxAge,
    			 WeatherReadingKind.Forecast => ForecastMaxAge,
    				_ => TimeSpan.Zero
		    };

		    var candidates = readings
   		    .Where(r => r.Kind == source)
                    .Where(r => r.FetchedAt <= now)
                    .Where(r => now - r.FetchedAt <= maximumAge)
		    .Where(r => source == WeatherReadingKind.Observation
 	               ? r.AppliesAt <= now
 	               : r.AppliesAt >= now &&
    	               r.AppliesAt <= now.AddHours(rule.HorizonHours))
 	            .OrderBy(r => r.AppliesAt)
  		    .ToList();

                    var trigger = FindSustainedTrigger(
                        candidates,
                        rule.SustainedHours,
                        rule,
                        threshold);

                    if (trigger is null)
                    {
                        if (source == WeatherReadingKind.Observation && active is not null)
                        {
                            await TryRecoverObservationAsync(
                                active,
                                candidates,
                                rule,
                                threshold,
                                now,
                                ct);
                        }

                        continue;
                    }

                    if (active is not null)
                    {
                        if (_unitOfWork is null || _eventRepository is null)
                            continue;

                        await _unitOfWork.BeginTransactionAsync(ct);

                        try
                        {
                            active.RepeatCount++;
                            active.LastEvaluatedAt = now;

                            await _alerts.UpdateAsync(active, ct);

                            await _eventRepository.AddAsync(new AlertEvent
                            {
                                AlertId = active.AlertId,
                                EventType = AlertEventType.Repeated,
                                OccurredAt = now,
                                Payload = System.Text.Json.JsonSerializer.Serialize(new
                                {
                                    active.RepeatCount,
                                    active.RuleVersion,
                                    Source = source.ToString()
                                })
                            }, ct);

                            await _unitOfWork.CommitAsync(ct);
                        }
                        catch
                        {
                            await _unitOfWork.RollbackAsync(ct);
                            throw;
                        }

                        continue;
                    }

                    var stockSnapshot = await BuildStockSnapshotAsync(room.RoomId, now);

                    var alert = new Alert
                    {
                        RoomId = room.RoomId,
                        RuleId = rule.RuleId,
                        RuleVersion = rule.Version,
                        WeatherReadingId = trigger.Id,
                        RoomRequirementId = room.Id,
                        SourceType = source,
                        Severity = rule.Severity,
                        State = AlertState.Open,
                        ThresholdSnapshot = threshold,
                        RaisedAt = now,
                        LastEvaluatedAt = now,
                        RuleSnapshot = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            rule.Code,
                            rule.Version,
                            Condition = rule.Condition.ToString(),
                            Threshold = threshold,
                            rule.SustainedHours,
                            rule.HorizonHours,
                            Severity = rule.Severity.ToString()
                        }),
                        StockSnapshot = stockSnapshot
                    };

                    if (_unitOfWork is null || _eventRepository is null)
                        continue;

                    await _unitOfWork.BeginTransactionAsync(ct);

                    try
                    {
                        await _alerts.CreateAsync(alert, ct);

                        await _eventRepository.AddAsync(new AlertEvent
                        {
                            AlertId = alert.AlertId,
                            EventType = AlertEventType.Raised,
                            OccurredAt = now,
                            ActorUserId = null,
                            Payload = System.Text.Json.JsonSerializer.Serialize(new
                            {
                                alert.RoomId,
                                alert.RuleId,
                                alert.RuleVersion,
                                Source = source.ToString(),
                                Severity = alert.Severity.ToString(),
                                Threshold = threshold,
                                WeatherReadingId = trigger.Id
                            })
                        }, ct);

                        await _unitOfWork.CommitAsync(ct);
                    }
                    catch (AlertAlreadyActiveException)
                    {
                        await _unitOfWork.RollbackAsync(ct);

                        // Another worker already created the active alert.
                        continue;
                    }
                    catch
                    {
                        await _unitOfWork.RollbackAsync(ct);
                        throw;
                    }
                }
            }
        }
    }

    private async Task<bool> TryExpireForecastAsync(
        Alert active,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (_unitOfWork is null ||
            _eventRepository is null ||
            active.WeatherReadingId is null)
            return false;

        var original = await _readings.GetByIdAsync(
            active.WeatherReadingId.Value,
            ct);

        if (original is null ||
            original.Kind != WeatherReadingKind.Forecast ||
            original.AppliesAt > now)
            return false;

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            active.State = AlertState.Resolved;
            active.ResolvedAt = now;
            active.ResolutionReason = "ForecastExpired";
            active.LastEvaluatedAt = now;

            await _alerts.UpdateAsync(active, ct);

            await _eventRepository.AddAsync(new AlertEvent
            {
                AlertId = active.AlertId,
                EventType = AlertEventType.Resolved,
                OccurredAt = now,
                ActorUserId = null,
                Payload = System.Text.Json.JsonSerializer.Serialize(new
                {
                    reason = "ForecastExpired",
                    forecastAppliesAt = original.AppliesAt
                })
            }, ct);

            await _unitOfWork.CommitAsync(ct);
            return true;
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    private async Task<bool> TryInvalidateForecastAsync(
        Alert active,
        AlertRule rule,
        decimal threshold,
        int locationId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (_unitOfWork is null ||
            _eventRepository is null ||
            active.WeatherReadingId is null)
            return false;

        var original = await _readings.GetByIdAsync(
            active.WeatherReadingId.Value,
            ct);

        if (original is null ||
            original.Kind != WeatherReadingKind.Forecast)
            return false;

        var newer = await _readings.GetLatestSuccessfulForecastReadingsAsync(
            locationId,
            original.FetchedAt,
            ct);

        if (newer.Count == 0)
            return false;

        var latestFetchAt = newer.Max(r => r.FetchedAt);

        // Missing or stale forecast data must not resolve an alert.
        if (now - latestFetchAt > TimeSpan.FromHours(6))
            return false;

        var forecastWindow = newer
            .Where(r => r.AppliesAt >= now &&
                        r.AppliesAt <= now.AddHours(rule.HorizonHours))
            .OrderBy(r => r.AppliesAt)
            .ToList();

        if (!HasSustainedSafePeriod(
                forecastWindow,
                rule,
                threshold))
            return false;

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            active.State = AlertState.Resolved;
            active.ResolvedAt = now;
            active.ResolutionReason = "ForecastInvalidated";
            active.LastEvaluatedAt = now;

            await _alerts.UpdateAsync(active, ct);

            await _eventRepository.AddAsync(new AlertEvent
            {
                AlertId = active.AlertId,
                EventType = AlertEventType.Resolved,
                OccurredAt = now,
                ActorUserId = null,
                Payload = System.Text.Json.JsonSerializer.Serialize(new
                {
                    reason = "ForecastInvalidated",
                    newForecastFetchedAt = latestFetchAt
                })
            }, ct);

            await _unitOfWork.CommitAsync(ct);
            return true;
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    private async Task<bool> TryRecoverObservationAsync(
        Alert active,
        IReadOnlyList<WeatherReading> freshObservations,
        AlertRule rule,
        decimal threshold,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (_unitOfWork is null || _eventRepository is null || freshObservations.Count == 0)
            return false;

        var recoveryThreshold = rule.Condition switch
        {
            RuleCondition.Heat => threshold - TemperatureHysteresisC,
            RuleCondition.Cold => threshold + TemperatureHysteresisC,
            RuleCondition.HumidHigh => threshold - HumidityHysteresisPct,
            RuleCondition.HumidLow => threshold + HumidityHysteresisPct,
            _ => threshold
        };

        if (!HasSustainedSafePeriod(freshObservations, rule, recoveryThreshold))
            return false;

        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            active.State = AlertState.Resolved;
            active.ResolvedAt = now;
            active.ResolutionReason = "ConditionRecovered";
            active.LastEvaluatedAt = now;

            await _alerts.UpdateAsync(active, ct);

            await _eventRepository.AddAsync(new AlertEvent
            {
                AlertId = active.AlertId,
                EventType = AlertEventType.Resolved,
                OccurredAt = now,
                ActorUserId = null,
                Payload = System.Text.Json.JsonSerializer.Serialize(new
                {
                    reason = "ConditionRecovered",
                    recoveryThreshold
                })
            }, ct);

            await _unitOfWork.CommitAsync(ct);
            return true;
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }

    private async Task<string> BuildStockSnapshotAsync(int roomId, DateTimeOffset now)
    {
        if (_stockRepository is null)
            return "{}";

        var balances = await _stockRepository.BalancesAsync(roomId, now);
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            asOf = now,
            items = balances.Select(b => new
            {
                b.ProductId,
                b.ProductName,
                b.Unit,
                b.OnHand
            })
        });
    }

    private static bool HasSustainedSafePeriod(
        IReadOnlyList<WeatherReading> readings,
        AlertRule rule,
        decimal threshold)
    {
        var window = new List<WeatherReading>();
        var requiredHours = Math.Max(1, rule.SustainedHours);

        foreach (var reading in readings.OrderBy(r => r.AppliesAt))
        {
            var isSafe = rule.Condition switch
            {
                RuleCondition.Heat => reading.TemperatureC < threshold,
                RuleCondition.Cold => reading.TemperatureC > threshold,
                RuleCondition.HumidHigh => reading.Humidity < threshold,
                RuleCondition.HumidLow => reading.Humidity > threshold,
                _ => false
            };

            if (!isSafe)
            {
                window.Clear();
                continue;
            }

            if (window.Count > 0 &&
                reading.AppliesAt - window[^1].AppliesAt >
                TimeSpan.FromHours(1.5))
            {
                window.Clear();
            }

            window.Add(reading);

            if (window.Count >= requiredHours &&
                reading.AppliesAt - window[0].AppliesAt >=
                TimeSpan.FromHours(requiredHours - 1))
            {
                return true;
            }
        }

        return false;
    }

    private static WeatherReading? FindSustainedTrigger(
        IReadOnlyList<WeatherReading> readings,
        int sustainedHours,
        AlertRule rule,
        decimal threshold)
    {
        if (readings.Count == 0)
            return null;

        var requiredHours = Math.Max(1, sustainedHours);
        var window = new List<WeatherReading>();

        foreach (var reading in readings.OrderBy(r => r.AppliesAt))
        {
            var isDangerous = rule.Condition switch
            {
                RuleCondition.Heat => reading.TemperatureC >= threshold,
                RuleCondition.Cold => reading.TemperatureC <= threshold,
                RuleCondition.HumidHigh => reading.Humidity >= threshold,
                RuleCondition.HumidLow => reading.Humidity <= threshold,
                _ => false
            };

            // A safe reading breaks the continuous danger period.
            if (!isDangerous)
            {
                window.Clear();
                continue;
            }

            // A gap greater than 1.5 hours breaks the period.
            if (window.Count > 0 &&
                reading.AppliesAt - window[^1].AppliesAt >
                TimeSpan.FromHours(1.5))
            {
                window.Clear();
            }

            window.Add(reading);

            while (window.Count > requiredHours)
                window.RemoveAt(0);

            if (window.Count >= requiredHours &&
                reading.AppliesAt - window[0].AppliesAt >=
                TimeSpan.FromHours(requiredHours - 1))
            {
                return reading;
            }
        }

        return null;
    }

    private async Task EvaluateStaleDataAsync(
        RoomRequirement room,
        AlertRule rule,
        int locationId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (_unitOfWork is null || _eventRepository is null)
            return;

        var latestFetchAt =
            await _readings.GetLatestSuccessfulObservationFetchAtAsync(
                locationId,
                ct);

        var active = await _alerts.GetActiveByIdentityAsync(
            room.RoomId,
            rule.RuleId,
            WeatherReadingKind.StaleData,
            ct);

        // Without a successful observation, recovery or staleness
        // cannot be established.
        if (latestFetchAt is null)
            return;

        var staleDuration = TimeSpan.FromHours(rule.SustainedHours);
        var isStale = now - latestFetchAt.Value >= staleDuration;

        // Fresh observation received: resolve an existing stale alert.
        if (!isStale)
        {
            if (active is null)
                return;

            await _unitOfWork.BeginTransactionAsync(ct);

            try
            {
                active.State = AlertState.Resolved;
                active.ResolvedAt = now;
                active.ResolutionReason = "ObservationRecovered";
                active.LastEvaluatedAt = now;

                await _alerts.UpdateAsync(active, ct);

                await _eventRepository.AddAsync(new AlertEvent
                {
                    AlertId = active.AlertId,
                    EventType = AlertEventType.Resolved,
                    OccurredAt = now,
                    Payload = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        reason = "ObservationRecovered",
                        latestSuccessfulObservationAt = latestFetchAt.Value
                    })
                }, ct);

                await _unitOfWork.CommitAsync(ct);
            }
            catch
            {
                await _unitOfWork.RollbackAsync(ct);
                throw;
            }

            return;
        }

        // Observation is still stale: repeat or raise the alert.
        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            if (active is not null)
            {
                active.RepeatCount++;
                active.LastEvaluatedAt = now;

                await _alerts.UpdateAsync(active, ct);

                await _eventRepository.AddAsync(new AlertEvent
                {
                    AlertId = active.AlertId,
                    EventType = AlertEventType.Repeated,
                    OccurredAt = now,
                    Payload = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        active.RepeatCount,
                        StaleDurationHours = rule.SustainedHours,
                        LatestSuccessfulObservationAt = latestFetchAt.Value
                    })
                }, ct);
            }
            else
            {
                var staleStockSnapshot = await BuildStockSnapshotAsync(room.RoomId, now);

                var alert = new Alert
                {
                    RoomId = room.RoomId,
                    RuleId = rule.RuleId,
                    RuleVersion = rule.Version,
                    RoomRequirementId = room.Id,
                    SourceType = WeatherReadingKind.StaleData,
                    Severity = rule.Severity,
                    State = AlertState.Open,
                    RaisedAt = now,
                    LastEvaluatedAt = now,
                    RuleSnapshot = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        rule.Code,
                        rule.Version,
                        Condition = rule.Condition.ToString(),
                        rule.SustainedHours,
                        rule.HorizonHours,
                        Severity = rule.Severity.ToString(),
                        LatestSuccessfulObservationAt = latestFetchAt.Value
                    }),
                    StockSnapshot = staleStockSnapshot
                };

                await _alerts.CreateAsync(alert, ct);

                await _eventRepository.AddAsync(new AlertEvent
                {
                    AlertId = alert.AlertId,
                    EventType = AlertEventType.Raised,
                    OccurredAt = now,
                    Payload = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        alert.RoomId,
                        alert.RuleId,
                        alert.RuleVersion,
                        Source = WeatherReadingKind.StaleData.ToString(),
                        Severity = alert.Severity.ToString(),
                        StaleDurationHours = rule.SustainedHours,
                        LatestSuccessfulObservationAt = latestFetchAt.Value
                    })
                }, ct);
            }

            await _unitOfWork.CommitAsync(ct);
        }
        catch (AlertAlreadyActiveException)
        {
            await _unitOfWork.RollbackAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }
}
