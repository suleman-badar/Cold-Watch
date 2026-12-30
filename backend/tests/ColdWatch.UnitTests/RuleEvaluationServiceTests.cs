
using ColdWatch.Application.Alerts.Exceptions;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using Moq;
using Xunit;

namespace ColdWatch.UnitTests;

public sealed class RuleEvaluationServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static AlertRule CreateRule() => new()
    {
        RuleId = 1,
        Code = "HEAT-TEST",
        RuleName = "Heat test",
        Version = 1,
        Condition = RuleCondition.Heat,
        ThresholdMargin = 2m,
        SustainedHours = 2,
        HorizonHours = 24,
        EvaluationSource = RuleEvaluationSource.Actual,
        Severity = AlertSeverity.Warning,
        IsActive = true,
        CreatedAt = Now.AddDays(-1),
        UpdatedAt = Now.AddDays(-1)
    };

   private static AlertRule CreateStaleRule(
	    int sustainedHours,
	    AlertSeverity severity) => new()
   {
        RuleId = 1,
    	Code = severity == AlertSeverity.Warning ? "STALE_W" : "STALE_C",
    	RuleName = "Stale weather data",
    	Version = 1,
    	Condition = RuleCondition.StaleData,
    	Metric = null,
    	Operator = null,
    	ThresholdMargin = 0m,
    	SustainedHours = sustainedHours,
    	HorizonHours = sustainedHours,
    	EvaluationSource = RuleEvaluationSource.Actual,
    	Severity = severity,
    	IsActive = true,
    	CreatedAt = Now.AddDays(-1),
    	UpdatedAt = Now.AddDays(-1)
    };

    private static RoomRequirement CreateRoom() => new()
    {
        RoomRequirementId = 10,
        RoomId = 20,
        AmbientMinC = 2m,
        AmbientMaxC = 10m,
        EffectiveFrom = DateOnly.FromDateTime(Now.AddDays(-1).DateTime)
    };

    private static WeatherReading Reading(
    long id,
    int hoursAgo,
    decimal temperature,
    DateTimeOffset? fetchedAt = null,
    WeatherReadingKind kind = WeatherReadingKind.Observation,
    DateTimeOffset? appliesAt = null) => new()
{
    WeatherReadingId = id,
    LocationId = 1,
    AppliesAt = appliesAt ?? Now.AddHours(-hoursAgo),
    FetchedAt = fetchedAt ?? Now.AddHours(-hoursAgo),
    TemperatureC = temperature,
    Kind = kind
};

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var mock = new Mock<IUnitOfWork>();

        mock.Setup(x => x.BeginTransactionAsync(
            It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        mock.Setup(x => x.CommitAsync(
            It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        mock.Setup(x => x.RollbackAsync(
            It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return mock;
    }

    private static (
        Mock<IAlertRuleRepository> Rules,
        Mock<IWeatherReadingRepository> Readings,
        Mock<IRoomRequirementRepository> Requirements,
        Mock<IAlertRepository> Alerts,
        Mock<IClock> Clock,
        Mock<IUnitOfWork> UnitOfWork,
        Mock<IAlertEventRepository> Events,
        RuleEvaluationService Service) CreateFixture(
            IReadOnlyList<WeatherReading> readings,
	    Alert? activeAlert = null,
	    AlertRule? ruleOverride = null,
	    DateTimeOffset? latestObservationFetchAt = null,
	    WeatherReading? originalForecast = null,
	    IReadOnlyList<WeatherReading>? newerForecastReadings = null)
    {
        var rules = new Mock<IAlertRuleRepository>();
        var weather = new Mock<IWeatherReadingRepository>();
        var requirements = new Mock<IRoomRequirementRepository>();
        var alerts = new Mock<IAlertRepository>();
        var clock = new Mock<IClock>();
        var unitOfWork = CreateUnitOfWork();
        var events = new Mock<IAlertEventRepository>();

        rules.Setup(x => x.GetActiveRulesAsync(
    	       It.IsAny<CancellationToken>()))
    	       .ReturnsAsync(new[] { ruleOverride ?? CreateRule() });

        requirements.Setup(x => x.GetCurrentByLocationAsync(
            1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { CreateRoom() });

        weather.Setup(x => x.GetByLocationSinceAsync(
            1,
            It.IsAny<DateTimeOffset>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(readings);

	weather.Setup(x => x.GetLatestSuccessfulObservationFetchAtAsync(
	    1,
	    It.IsAny<CancellationToken>()))
	    .ReturnsAsync(latestObservationFetchAt);

	weather.Setup(x => x.GetByIdAsync(
	    It.IsAny<long>(),
	    It.IsAny<CancellationToken>()))
	    .ReturnsAsync((long id, CancellationToken ct) =>
	        originalForecast?.WeatherReadingId == id
	            ? originalForecast
	            : null);

	weather.Setup(x => x.GetLatestSuccessfulForecastReadingsAsync(
	    1,
	    It.IsAny<DateTimeOffset>(),
	    It.IsAny<CancellationToken>()))
 	   .ReturnsAsync(
	        newerForecastReadings ?? Array.Empty<WeatherReading>());
	        alerts.Setup(x => x.GetActiveByIdentityAsync(
   	    20,
	    It.IsAny<int>(),
	    It.IsAny<WeatherReadingKind>(),
	    It.IsAny<CancellationToken>()))
	    .ReturnsAsync(activeAlert);

        clock.SetupGet(x => x.UtcNow).Returns(Now);

        var service = new RuleEvaluationService(
            rules.Object,
            weather.Object,
            requirements.Object,
            alerts.Object,
            clock.Object,
            unitOfWork.Object,
            events.Object);

        return (
            rules,
            weather,
            requirements,
            alerts,
            clock,
            unitOfWork,
            events,
            service);
    }

    [Fact]
    public async Task EvaluateLocationWeatherAsync_DangerousReadings_CreatesAlertAndRaisedEvent()
    {
        var fixture = CreateFixture(new[]
        {
            Reading(101, 2, 9m),
            Reading(102, 1, 9m)
        });

        Alert? createdAlert = null;
        AlertEvent? createdEvent = null;

        fixture.Alerts
            .Setup(x => x.CreateAsync(
                It.IsAny<Alert>(),
                It.IsAny<CancellationToken>()))
            .Callback<Alert, CancellationToken>((alert, _) =>
            {
                createdAlert = alert;
                alert.AlertId = 500;
            })
            .Returns(Task.CompletedTask);

        fixture.Events
            .Setup(x => x.AddAsync(
                It.IsAny<AlertEvent>(),
                It.IsAny<CancellationToken>()))
            .Callback<AlertEvent, CancellationToken>(
                (alertEvent, _) => createdEvent = alertEvent)
            .Returns(Task.CompletedTask);

        await fixture.Service.EvaluateLocationWeatherAsync(1);

        Assert.NotNull(createdAlert);
        Assert.Equal(AlertState.Open, createdAlert.State);
        Assert.Equal(20, createdAlert.RoomId);
        Assert.Equal(1, createdAlert.RuleId);
        Assert.Equal(8m, createdAlert.ThresholdSnapshot);

        Assert.NotNull(createdEvent);
        Assert.Equal(500, createdEvent.AlertId);
        Assert.Equal(AlertEventType.Raised, createdEvent.EventType);

        fixture.UnitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        fixture.UnitOfWork.Verify(
            x => x.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task EvaluateLocationWeatherAsync_SafeReadingResetsDangerPeriod()
    {
        var fixture = CreateFixture(new[]
        {
            Reading(101, 3, 9m),
            Reading(102, 2, 7m),
            Reading(103, 1, 9m)
        });

        await fixture.Service.EvaluateLocationWeatherAsync(1);

        fixture.Alerts.Verify(
            x => x.CreateAsync(
                It.IsAny<Alert>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        fixture.UnitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EvaluateLocationWeatherAsync_DuplicateActiveAlert_RollsBack()
    {
        var fixture = CreateFixture(new[]
        {
            Reading(101, 2, 9m),
            Reading(102, 1, 9m)
        });

        fixture.Alerts
            .Setup(x => x.CreateAsync(
                It.IsAny<Alert>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AlertAlreadyActiveException());

        await fixture.Service.EvaluateLocationWeatherAsync(1);

        fixture.UnitOfWork.Verify(
            x => x.RollbackAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        fixture.UnitOfWork.Verify(
            x => x.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Never);

        fixture.Events.Verify(
            x => x.AddAsync(
                It.IsAny<AlertEvent>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EvaluateLocationWeatherAsync_ExistingAlert_IncrementsRepeatCount()
    {
        var activeAlert = new Alert
        {
            AlertId = 700,
            RoomId = 20,
            RuleId = 1,
            RuleVersion = 1,
            SourceType = WeatherReadingKind.Observation,
            Severity = AlertSeverity.Warning,
            State = AlertState.Open,
            RepeatCount = 1,
            RaisedAt = Now.AddHours(-3),
            LastEvaluatedAt = Now.AddHours(-2)
        };

        var fixture = CreateFixture(
            new[]
            {
                Reading(101, 2, 9m),
                Reading(102, 1, 9m)
            },
            activeAlert);

        AlertEvent? repeatedEvent = null;

        fixture.Events
            .Setup(x => x.AddAsync(
                It.IsAny<AlertEvent>(),
                It.IsAny<CancellationToken>()))
            .Callback<AlertEvent, CancellationToken>(
                (alertEvent, _) => repeatedEvent = alertEvent)
            .Returns(Task.CompletedTask);

        await fixture.Service.EvaluateLocationWeatherAsync(1);

        Assert.Equal(2, activeAlert.RepeatCount);

        fixture.Alerts.Verify(
            x => x.UpdateAsync(
                activeAlert,
                It.IsAny<CancellationToken>()),
            Times.Once);

        Assert.NotNull(repeatedEvent);
        Assert.Equal(AlertEventType.Repeated, repeatedEvent.EventType);
        Assert.Equal(700, repeatedEvent.AlertId);

        fixture.UnitOfWork.Verify(
            x => x.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }


[Fact]
public async Task EvaluateLocationWeatherAsync_FreshObservation_DoesNotCreateStaleAlert()
{
    var fixture = CreateFixture(
        Array.Empty<WeatherReading>(),
        ruleOverride: CreateStaleRule(6, AlertSeverity.Warning),
        latestObservationFetchAt: Now.AddHours(-5));

    await fixture.Service.EvaluateLocationWeatherAsync(1);

    fixture.Alerts.Verify(
        x => x.CreateAsync(
            It.IsAny<Alert>(),
            It.IsAny<CancellationToken>()),
        Times.Never);

    fixture.UnitOfWork.Verify(
        x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()),
        Times.Never);
}

[Fact]
public async Task EvaluateLocationWeatherAsync_SixHoursStale_CreatesWarningAlert()
{
    var fixture = CreateFixture(
        Array.Empty<WeatherReading>(),
        ruleOverride: CreateStaleRule(6, AlertSeverity.Warning),
        latestObservationFetchAt: Now.AddHours(-7));

    Alert? createdAlert = null;
    AlertEvent? createdEvent = null;

    fixture.Alerts
        .Setup(x => x.CreateAsync(
            It.IsAny<Alert>(),
            It.IsAny<CancellationToken>()))
        .Callback<Alert, CancellationToken>((alert, _) =>
        {
            createdAlert = alert;
            alert.AlertId = 801;
        })
        .Returns(Task.CompletedTask);

    fixture.Events
        .Setup(x => x.AddAsync(
            It.IsAny<AlertEvent>(),
            It.IsAny<CancellationToken>()))
        .Callback<AlertEvent, CancellationToken>(
            (alertEvent, _) => createdEvent = alertEvent)
        .Returns(Task.CompletedTask);

    await fixture.Service.EvaluateLocationWeatherAsync(1);

    Assert.NotNull(createdAlert);
    Assert.Equal(AlertSeverity.Warning, createdAlert.Severity);
    Assert.Equal(WeatherReadingKind.StaleData, createdAlert.SourceType);

    Assert.NotNull(createdEvent);
    Assert.Equal(AlertEventType.Raised, createdEvent.EventType);

    fixture.UnitOfWork.Verify(
        x => x.CommitAsync(It.IsAny<CancellationToken>()),
        Times.Once);
}

[Fact]
public async Task EvaluateLocationWeatherAsync_TwentyFourHoursStale_CreatesCriticalAlert()
{
    var fixture = CreateFixture(
        Array.Empty<WeatherReading>(),
        ruleOverride: CreateStaleRule(24, AlertSeverity.Critical),
        latestObservationFetchAt: Now.AddHours(-25));

    Alert? createdAlert = null;

    fixture.Alerts
        .Setup(x => x.CreateAsync(
            It.IsAny<Alert>(),
            It.IsAny<CancellationToken>()))
        .Callback<Alert, CancellationToken>((alert, _) =>
        {
            createdAlert = alert;
            alert.AlertId = 802;
        })
        .Returns(Task.CompletedTask);

    await fixture.Service.EvaluateLocationWeatherAsync(1);

    Assert.NotNull(createdAlert);
    Assert.Equal(AlertSeverity.Critical, createdAlert.Severity);
    Assert.Equal(WeatherReadingKind.StaleData, createdAlert.SourceType);

    fixture.UnitOfWork.Verify(
        x => x.CommitAsync(It.IsAny<CancellationToken>()),
        Times.Once);
}

[Fact]
public async Task EvaluateLocationWeatherAsync_ExistingStaleAlert_IncrementsRepeatCount()
{
    var activeAlert = new Alert
    {
        AlertId = 803,
        RoomId = 20,
        RuleId = 1,
        RuleVersion = 1,
        SourceType = WeatherReadingKind.StaleData,
        Severity = AlertSeverity.Warning,
        State = AlertState.Open,
        RepeatCount = 1,
        RaisedAt = Now.AddHours(-8),
        LastEvaluatedAt = Now.AddHours(-7)
    };

    var fixture = CreateFixture(
        Array.Empty<WeatherReading>(),
        activeAlert,
        CreateStaleRule(6, AlertSeverity.Warning),
        Now.AddHours(-8));

    AlertEvent? repeatedEvent = null;

    fixture.Events
        .Setup(x => x.AddAsync(
            It.IsAny<AlertEvent>(),
            It.IsAny<CancellationToken>()))
        .Callback<AlertEvent, CancellationToken>(
            (alertEvent, _) => repeatedEvent = alertEvent)
        .Returns(Task.CompletedTask);

    await fixture.Service.EvaluateLocationWeatherAsync(1);

    Assert.Equal(2, activeAlert.RepeatCount);

    fixture.Alerts.Verify(
        x => x.UpdateAsync(
            activeAlert,
            It.IsAny<CancellationToken>()),
        Times.Once);

    Assert.NotNull(repeatedEvent);
    Assert.Equal(AlertEventType.Repeated, repeatedEvent.EventType);

    fixture.UnitOfWork.Verify(
        x => x.CommitAsync(It.IsAny<CancellationToken>()),
        Times.Once);
}

    [Fact]
    public async Task EvaluateLocationWeatherAsync_FreshObservation_ResolvesExistingStaleAlert()
    {
        var activeAlert = new Alert
        {
            AlertId = 804,
            RoomId = 20,
            RuleId = 1,
            RuleVersion = 1,
            SourceType = WeatherReadingKind.StaleData,
            Severity = AlertSeverity.Warning,
            State = AlertState.Open,
            RepeatCount = 1,
            RaisedAt = Now.AddHours(-8),
            LastEvaluatedAt = Now.AddHours(-7)
        };

        var fixture = CreateFixture(
            Array.Empty<WeatherReading>(),
            activeAlert,
            CreateStaleRule(6, AlertSeverity.Warning),
            Now.AddHours(-1));

        AlertEvent? resolvedEvent = null;

        fixture.Events
            .Setup(x => x.AddAsync(
                It.IsAny<AlertEvent>(),
                It.IsAny<CancellationToken>()))
            .Callback<AlertEvent, CancellationToken>(
                (alertEvent, _) => resolvedEvent = alertEvent)
            .Returns(Task.CompletedTask);

        await fixture.Service.EvaluateLocationWeatherAsync(1);

        Assert.Equal(AlertState.Resolved, activeAlert.State);
        Assert.Equal("ObservationRecovered", activeAlert.ResolutionReason);
        Assert.Equal(Now, activeAlert.ResolvedAt);

        fixture.Alerts.Verify(
            x => x.UpdateAsync(
                activeAlert,
                It.IsAny<CancellationToken>()),
            Times.Once);

        Assert.NotNull(resolvedEvent);
        Assert.Equal(804, resolvedEvent.AlertId);
        Assert.Equal(AlertEventType.Resolved, resolvedEvent.EventType);

        fixture.UnitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        fixture.UnitOfWork.Verify(
            x => x.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task EvaluateLocationWeatherAsync_ObservationOlderThanTwoHours_DoesNotCreateAlert()
    {
        var fixture = CreateFixture(new[]
        {
            Reading(101, 2, 9m, fetchedAt: Now.AddHours(-3)),
            Reading(102, 1, 9m, fetchedAt: Now.AddHours(-3))
        });

        await fixture.Service.EvaluateLocationWeatherAsync(1);

        fixture.Alerts.Verify(
            x => x.CreateAsync(
                It.IsAny<Alert>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EvaluateLocationWeatherAsync_ForecastOlderThanSixHours_DoesNotCreateAlert()
    {
        var forecastRule = CreateRule();
        forecastRule.EvaluationSource = RuleEvaluationSource.Forecast;

        var fixture = CreateFixture(
            new[]
            {
                Reading(
                    201,
                    0,
                    9m,
                    fetchedAt: Now.AddHours(-7),
                    kind: WeatherReadingKind.Forecast,
                    appliesAt: Now.AddHours(1)),

                Reading(
                    202,
                    0,
                    9m,
                    fetchedAt: Now.AddHours(-7),
                    kind: WeatherReadingKind.Forecast,
                    appliesAt: Now.AddHours(2))
            },
            ruleOverride: forecastRule);

        await fixture.Service.EvaluateLocationWeatherAsync(1);

        fixture.Alerts.Verify(
            x => x.CreateAsync(
                It.IsAny<Alert>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

[Fact]
public async Task EvaluateLocationWeatherAsync_SafeNewForecast_ResolvesActiveForecastAlert()
{
    var forecastRule = CreateRule();
    forecastRule.EvaluationSource = RuleEvaluationSource.Forecast;

    var activeAlert = new Alert
    {
        AlertId = 900,
        RoomId = 20,
        RuleId = 1,
        RuleVersion = 1,
        WeatherReadingId = 301,
        SourceType = WeatherReadingKind.Forecast,
        Severity = AlertSeverity.Warning,
        State = AlertState.Open,
        RaisedAt = Now.AddHours(-2),
        LastEvaluatedAt = Now.AddHours(-1)
    };

    var originalForecast = Reading(
        301,
        0,
        9m,
        fetchedAt: Now.AddHours(-3),
        kind: WeatherReadingKind.Forecast,
        appliesAt: Now.AddHours(1));

    var newerForecasts = new[]
    {
        Reading(
            302,
            0,
            7m,
            fetchedAt: Now.AddHours(-1),
            kind: WeatherReadingKind.Forecast,
            appliesAt: Now.AddHours(1)),

        Reading(
            303,
            0,
            7m,
            fetchedAt: Now.AddHours(-1),
            kind: WeatherReadingKind.Forecast,
            appliesAt: Now.AddHours(2))
    };

    var fixture = CreateFixture(
        Array.Empty<WeatherReading>(),
        activeAlert,
        forecastRule,
        originalForecast: originalForecast,
        newerForecastReadings: newerForecasts);

    AlertEvent? resolvedEvent = null;

    fixture.Events
        .Setup(x => x.AddAsync(
            It.IsAny<AlertEvent>(),
            It.IsAny<CancellationToken>()))
        .Callback<AlertEvent, CancellationToken>(
            (alertEvent, _) => resolvedEvent = alertEvent)
        .Returns(Task.CompletedTask);

    await fixture.Service.EvaluateLocationWeatherAsync(1);

    Assert.Equal(AlertState.Resolved, activeAlert.State);
    Assert.Equal("ForecastInvalidated", activeAlert.ResolutionReason);

    Assert.NotNull(resolvedEvent);
    Assert.Equal(900, resolvedEvent.AlertId);
    Assert.Equal(AlertEventType.Resolved, resolvedEvent.EventType);

    fixture.UnitOfWork.Verify(
        x => x.CommitAsync(It.IsAny<CancellationToken>()),
        Times.Once);
}

[Fact]
public async Task EvaluateLocationWeatherAsync_GapInSafeForecast_DoesNotResolveActiveAlert()
{
    var forecastRule = CreateRule();
    forecastRule.EvaluationSource = RuleEvaluationSource.Forecast;

    var activeAlert = new Alert
    {
        AlertId = 901,
        RoomId = 20,
        RuleId = 1,
        RuleVersion = 1,
        WeatherReadingId = 401,
        SourceType = WeatherReadingKind.Forecast,
        Severity = AlertSeverity.Warning,
        State = AlertState.Open,
        RaisedAt = Now.AddHours(-2),
        LastEvaluatedAt = Now.AddHours(-1)
    };

    var originalForecast = Reading(
        401, 0, 9m,
        fetchedAt: Now.AddHours(-3),
        kind: WeatherReadingKind.Forecast,
        appliesAt: Now.AddHours(1));

    var newerForecasts = new[]
    {
        Reading(
            402, 0, 7m,
            fetchedAt: Now.AddHours(-1),
            kind: WeatherReadingKind.Forecast,
            appliesAt: Now.AddHours(1)),

        Reading(
            403, 0, 7m,
            fetchedAt: Now.AddHours(-1),
            kind: WeatherReadingKind.Forecast,
            appliesAt: Now.AddHours(3))
    };

    var fixture = CreateFixture(
        Array.Empty<WeatherReading>(),
        activeAlert,
        forecastRule,
        originalForecast: originalForecast,
        newerForecastReadings: newerForecasts);

    await fixture.Service.EvaluateLocationWeatherAsync(1);

    Assert.Equal(AlertState.Open, activeAlert.State);

    fixture.Alerts.Verify(
        x => x.UpdateAsync(
            It.Is<Alert>(a => a.ResolutionReason == "ForecastInvalidated"),
            It.IsAny<CancellationToken>()),
        Times.Never);

    fixture.UnitOfWork.Verify(
        x => x.CommitAsync(It.IsAny<CancellationToken>()),
        Times.Never);
}

[Fact]
public async Task EvaluateLocationWeatherAsync_ExpiredOriginalForecast_ResolvesActiveAlert()
{
    var forecastRule = CreateRule();
    forecastRule.EvaluationSource = RuleEvaluationSource.Forecast;

    var activeAlert = new Alert
    {
        AlertId = 902,
        RoomId = 20,
        RuleId = 1,
        RuleVersion = 1,
        WeatherReadingId = 501,
        SourceType = WeatherReadingKind.Forecast,
        Severity = AlertSeverity.Warning,
        State = AlertState.Open,
        RaisedAt = Now.AddHours(-3),
        LastEvaluatedAt = Now.AddHours(-2)
    };

    var originalForecast = Reading(
        501, 0, 9m,
        fetchedAt: Now.AddHours(-4),
        kind: WeatherReadingKind.Forecast,
        appliesAt: Now.AddHours(-1));

    var fixture = CreateFixture(
        Array.Empty<WeatherReading>(),
        activeAlert,
        forecastRule,
        originalForecast: originalForecast);

    AlertEvent? resolvedEvent = null;

    fixture.Events
        .Setup(x => x.AddAsync(
            It.IsAny<AlertEvent>(),
            It.IsAny<CancellationToken>()))
        .Callback<AlertEvent, CancellationToken>(
            (e, _) => resolvedEvent = e)
        .Returns(Task.CompletedTask);

    await fixture.Service.EvaluateLocationWeatherAsync(1);

    Assert.Equal(AlertState.Resolved, activeAlert.State);
    Assert.Equal("ForecastExpired", activeAlert.ResolutionReason);
    Assert.Equal(Now, activeAlert.ResolvedAt);

    Assert.NotNull(resolvedEvent);
    Assert.Equal(AlertEventType.Resolved, resolvedEvent.EventType);
    Assert.Contains("ForecastExpired", resolvedEvent.Payload);

    fixture.UnitOfWork.Verify(
        x => x.CommitAsync(It.IsAny<CancellationToken>()),
        Times.Once);
}
}
