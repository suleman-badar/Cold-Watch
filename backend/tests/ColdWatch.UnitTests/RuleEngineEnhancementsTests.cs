using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Stock.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using FluentAssertions;
using FluentAssertions.Execution;
using Moq;

namespace ColdWatch.UnitTests;

public sealed class RuleEngineEnhancementsTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EvaluateLocationWeatherAsync_HumidHigh_RaisesAlertAndCapturesStockSnapshot()
    {
        var rule = new AlertRule
        {
            RuleId = 50,
            Code = "HUMID_HIGH_W",
            RuleName = "High outdoor humidity",
            Version = 1,
            Condition = RuleCondition.HumidHigh,
            Metric = RuleMetric.Humidity,
            Operator = RuleOperator.GreaterThanOrEqual,
            ThresholdMargin = 10m,
            SustainedHours = 2,
            HorizonHours = 24,
            EvaluationSource = RuleEvaluationSource.Actual,
            Severity = AlertSeverity.Warning,
            IsActive = true
        };

        var req = new RoomRequirement
        {
            Id = 9,
            RoomId = 4,
            MinTempC = 2m,
            MaxTempC = 8m,
            MinHumidity = 30m,
            MaxHumidity = 70m,
            AmbientMinC = -5m,
            AmbientMaxC = 40m
        };

        var readings = new[]
        {
            new WeatherReading { Id = 101, LocationId = 4, Kind = WeatherReadingKind.Observation, AppliesAt = Now.AddHours(-1).UtcDateTime, FetchedAt = Now.AddMinutes(-20).UtcDateTime, TemperatureC = 32m, Humidity = 81m },
            new WeatherReading { Id = 102, LocationId = 4, Kind = WeatherReadingKind.Observation, AppliesAt = Now.UtcDateTime, FetchedAt = Now.AddMinutes(-5).UtcDateTime, TemperatureC = 33m, Humidity = 82m }
        };

        var rulesRepo = new Mock<IAlertRuleRepository>();
        rulesRepo.Setup(r => r.GetActiveRulesAsync(default)).ReturnsAsync([rule]);

        var readingsRepo = new Mock<IWeatherReadingRepository>();
        readingsRepo.Setup(r => r.GetByLocationSinceAsync(4, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(readings);

        var reqRepo = new Mock<IRoomRequirementRepository>();
        reqRepo.Setup(r => r.GetCurrentByLocationAsync(4, default)).ReturnsAsync([req]);

        Alert? created = null;
        var alertRepo = new Mock<IAlertRepository>();
        alertRepo.Setup(r => r.CreateAsync(It.IsAny<Alert>(), default))
            .Callback<Alert, CancellationToken>((a, _) => { a.AlertId = 77; created = a; })
            .Returns(Task.CompletedTask);

        var stockRepo = new Mock<IStockMovementRepository>();
        stockRepo.Setup(s => s.BalancesAsync(4, Now))
            .ReturnsAsync([new StockBalance { ProductId = 4, ProductName = "Vaccines", Unit = "dose", OnHand = 730m }]);

        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(Now);
        var uow = new Mock<IUnitOfWork>();
        var events = new Mock<IAlertEventRepository>();

        var sut = new RuleEvaluationService(
            rulesRepo.Object,
            readingsRepo.Object,
            reqRepo.Object,
            alertRepo.Object,
            clock.Object,
            uow.Object,
            events.Object,
            stockRepo.Object);

        await sut.EvaluateLocationWeatherAsync(4);

        using (new AssertionScope())
        {
            created.Should().NotBeNull();
            created!.ThresholdSnapshot.Should().Be(80m);
            created.Severity.Should().Be(AlertSeverity.Warning);
            created.WeatherReadingId.Should().Be(102);
            created.StockSnapshot.Should().Contain("Vaccines").And.Contain("730");
        }
    }

    [Fact]
    public async Task EvaluateLocationWeatherAsync_HumidLow_RaisesAlertWhenBelowMinMinusMargin()
    {
        var rule = new AlertRule
        {
            RuleId = 51,
            Code = "HUMID_LOW_W",
            RuleName = "Low outdoor humidity",
            Version = 1,
            Condition = RuleCondition.HumidLow,
            Metric = RuleMetric.Humidity,
            Operator = RuleOperator.LessThanOrEqual,
            ThresholdMargin = 10m,
            SustainedHours = 2,
            HorizonHours = 24,
            EvaluationSource = RuleEvaluationSource.Actual,
            Severity = AlertSeverity.Warning,
            IsActive = true
        };

        var req = new RoomRequirement
        {
            Id = 10,
            RoomId = 5,
            MinHumidity = 80m,
            MaxHumidity = 95m,
            AmbientMinC = -5m,
            AmbientMaxC = 45m
        };

        var readings = new[]
        {
            new WeatherReading { Id = 201, LocationId = 1, Kind = WeatherReadingKind.Observation, AppliesAt = Now.AddHours(-1).UtcDateTime, FetchedAt = Now.AddMinutes(-15).UtcDateTime, TemperatureC = 30m, Humidity = 68m },
            new WeatherReading { Id = 202, LocationId = 1, Kind = WeatherReadingKind.Observation, AppliesAt = Now.UtcDateTime, FetchedAt = Now.AddMinutes(-5).UtcDateTime, TemperatureC = 30m, Humidity = 65m }
        };

        var rulesRepo = new Mock<IAlertRuleRepository>();
        rulesRepo.Setup(r => r.GetActiveRulesAsync(default)).ReturnsAsync([rule]);
        var readingsRepo = new Mock<IWeatherReadingRepository>();
        readingsRepo.Setup(r => r.GetByLocationSinceAsync(1, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(readings);
        var reqRepo = new Mock<IRoomRequirementRepository>();
        reqRepo.Setup(r => r.GetCurrentByLocationAsync(1, default)).ReturnsAsync([req]);

        Alert? created = null;
        var alertRepo = new Mock<IAlertRepository>();
        alertRepo.Setup(r => r.CreateAsync(It.IsAny<Alert>(), default))
            .Callback<Alert, CancellationToken>((a, _) => { a.AlertId = 78; created = a; })
            .Returns(Task.CompletedTask);

        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(Now);

        var sut = new RuleEvaluationService(
            rulesRepo.Object,
            readingsRepo.Object,
            reqRepo.Object,
            alertRepo.Object,
            clock.Object,
            new Mock<IUnitOfWork>().Object,
            new Mock<IAlertEventRepository>().Object);

        await sut.EvaluateLocationWeatherAsync(1);

        created.Should().NotBeNull();
        created!.ThresholdSnapshot.Should().Be(70m);
    }

    [Theory]
    [InlineData(41.5, AlertState.Open, null)]
    [InlineData(40.5, AlertState.Resolved, "ConditionRecovered")]
    public async Task EvaluateLocationWeatherAsync_ObservationRecovery_RespectsOneDegreeHysteresis(
        decimal safeTempC,
        AlertState expectedState,
        string? expectedReason)
    {
        // Heat threshold = 45 - 3 = 42 C. Recovery requires < 41 C (1 C hysteresis) for 2 hours.
        var rule = new AlertRule
        {
            RuleId = 60,
            Code = "HEAT_W",
            RuleName = "High heat warning",
            Version = 1,
            Condition = RuleCondition.Heat,
            Metric = RuleMetric.Temperature,
            Operator = RuleOperator.GreaterThanOrEqual,
            ThresholdMargin = 3m,
            SustainedHours = 2,
            HorizonHours = 24,
            EvaluationSource = RuleEvaluationSource.Actual,
            Severity = AlertSeverity.Warning,
            IsActive = true
        };

        var req = new RoomRequirement
        {
            Id = 11,
            RoomId = 1,
            AmbientMinC = -5m,
            AmbientMaxC = 45m
        };

        var active = new Alert
        {
            AlertId = 999,
            RoomId = 1,
            RuleId = 60,
            SourceType = WeatherReadingKind.Observation,
            Severity = AlertSeverity.Warning,
            State = AlertState.Open,
            RaisedAt = Now.AddHours(-3)
        };

        var readings = new[]
        {
            new WeatherReading { Id = 301, LocationId = 1, Kind = WeatherReadingKind.Observation, AppliesAt = Now.AddHours(-1).UtcDateTime, FetchedAt = Now.AddMinutes(-20).UtcDateTime, TemperatureC = safeTempC, Humidity = 40m },
            new WeatherReading { Id = 302, LocationId = 1, Kind = WeatherReadingKind.Observation, AppliesAt = Now.UtcDateTime, FetchedAt = Now.AddMinutes(-5).UtcDateTime, TemperatureC = safeTempC, Humidity = 40m }
        };

        var rulesRepo = new Mock<IAlertRuleRepository>();
        rulesRepo.Setup(r => r.GetActiveRulesAsync(default)).ReturnsAsync([rule]);
        var readingsRepo = new Mock<IWeatherReadingRepository>();
        readingsRepo.Setup(r => r.GetByLocationSinceAsync(1, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(readings);
        var reqRepo = new Mock<IRoomRequirementRepository>();
        reqRepo.Setup(r => r.GetCurrentByLocationAsync(1, default)).ReturnsAsync([req]);

        var alertRepo = new Mock<IAlertRepository>();
        alertRepo.Setup(r => r.GetActiveByIdentityAsync(1, 60, WeatherReadingKind.Observation, default))
            .ReturnsAsync(active);

        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(Now);

        var sut = new RuleEvaluationService(
            rulesRepo.Object,
            readingsRepo.Object,
            reqRepo.Object,
            alertRepo.Object,
            clock.Object,
            new Mock<IUnitOfWork>().Object,
            new Mock<IAlertEventRepository>().Object);

        await sut.EvaluateLocationWeatherAsync(1);

        using (new AssertionScope())
        {
            active.State.Should().Be(expectedState);
            active.ResolutionReason.Should().Be(expectedReason);
        }
    }
}
