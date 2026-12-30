
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using FluentAssertions;
using Moq;

namespace ColdWatch.UnitTests;

public class AlertRuleServiceTests
{
    [Fact]
    public async Task CreateRuleAsync_ValidRule_SavesRuleWithTimestamps()
    {
        // Arrange: repository aur clock ke fake objects
        var repository = new Mock<IAlertRuleRepository>();

        var fixedTime = new DateTimeOffset(
            2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        var clock = new Mock<IClock>();
        clock.Setup(x => x.UtcNow).Returns(fixedTime);

        var service = new AlertRuleService(
            repository.Object,
            clock.Object);

        var rule = new AlertRule
        {
            RuleName = "High Temperature",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
            Metric = RuleMetric.Temperature,
            Operator = RuleOperator.GreaterThan,
            ThresholdMargin = 8,
            Severity = AlertSeverity.Critical,
            EvaluationSource = RuleEvaluationSource.Both
        };

        // Act: service ko rule create karne ko kehte hain
        await service.CreateRuleAsync(rule);

        // Assert: timestamps set hone chahiye
        rule.CreatedAt.Should().Be(fixedTime);
        rule.UpdatedAt.Should().Be(fixedTime);

        // Repository ko exactly once call hona chahiye
        repository.Verify(
            x => x.CreateAsync(rule, It.IsAny<CancellationToken>()),
            Times.Once);
    }


    [Fact]
    public async Task CreateRuleAsync_EmptyRuleName_ThrowsArgumentException()
    {
        // Arrange
        var repository = new Mock<IAlertRuleRepository>();
        var clock = new Mock<IClock>();

        var service = new AlertRuleService(
            repository.Object,
            clock.Object);

        var rule = new AlertRule
        {
            RuleName = " ",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
            Metric = RuleMetric.Temperature,
            Operator = RuleOperator.GreaterThan,
            ThresholdMargin = 8,
            Severity = AlertSeverity.Critical,
            EvaluationSource = RuleEvaluationSource.Both
        };

        // Act
        var action = async () => await service.CreateRuleAsync(rule);

        // Assert
        await action.Should()
            .ThrowAsync<ArgumentException>()
            .WithMessage("Rule name is required.");

        repository.Verify(
            x => x.CreateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task CreateRuleAsync_InvalidVersion_ThrowsArgumentException()
    {
        // Arrange
        var repository = new Mock<IAlertRuleRepository>();
        var clock = new Mock<IClock>();

        var service = new AlertRuleService(
            repository.Object,
            clock.Object);

        var rule = new AlertRule
        {
            RuleName = "High Temperature",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
            Metric = RuleMetric.Temperature,
            Operator = RuleOperator.GreaterThan,
            ThresholdMargin = 8,
            Severity = AlertSeverity.Critical,
            EvaluationSource = RuleEvaluationSource.Both,
            Version = 0
        };

        // Act
        var action = async () => await service.CreateRuleAsync(rule);

        // Assert
        await action.Should()
            .ThrowAsync<ArgumentException>()
            .WithMessage("Rule version must be at least 1.");

        repository.Verify(
            x => x.CreateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task CreateRuleAsync_InvalidMetric_ThrowsArgumentException()
    {
        // Arrange
        var repository = new Mock<IAlertRuleRepository>();
        var clock = new Mock<IClock>();

        var service = new AlertRuleService(
            repository.Object,
            clock.Object);

        var rule = new AlertRule
        {
            RuleName = "Invalid Metric Rule",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
            Metric = (RuleMetric)999,
            Operator = RuleOperator.GreaterThan,
            ThresholdMargin = 8,
            Severity = AlertSeverity.Critical,
            EvaluationSource = RuleEvaluationSource.Both
        };

        // Act
        var action = async () => await service.CreateRuleAsync(rule);

        // Assert
        await action.Should()
            .ThrowAsync<ArgumentException>()
            .WithMessage("Invalid rule metric.");

        repository.Verify(
            x => x.CreateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task CreateRuleAsync_InvalidOperator_ThrowsArgumentException()
    {
        // Arrange
        var repository = new Mock<IAlertRuleRepository>();
        var clock = new Mock<IClock>();

        var service = new AlertRuleService(
            repository.Object,
            clock.Object);

        var rule = new AlertRule
        {
            RuleName = "Invalid Operator Rule",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
            Metric = RuleMetric.Temperature,
            Operator = (RuleOperator)999,
            ThresholdMargin = 8,
            Severity = AlertSeverity.Critical,
            EvaluationSource = RuleEvaluationSource.Both
        };

        // Act
        var action = async () => await service.CreateRuleAsync(rule);

        // Assert
        await action.Should()
            .ThrowAsync<ArgumentException>()
            .WithMessage("Invalid rule operator.");

        repository.Verify(
            x => x.CreateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task CreateRuleAsync_InvalidSeverity_ThrowsArgumentException()
    {
        // Arrange
        var repository = new Mock<IAlertRuleRepository>();
        var clock = new Mock<IClock>();

        var service = new AlertRuleService(
            repository.Object,
            clock.Object);

        var rule = new AlertRule
        {
            RuleName = "Invalid Severity Rule",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
            Metric = RuleMetric.Temperature,
            Operator = RuleOperator.GreaterThan,
            ThresholdMargin = 8,
            Severity = (AlertSeverity)999,
            EvaluationSource = RuleEvaluationSource.Both
        };

        // Act
        var action = async () => await service.CreateRuleAsync(rule);

        // Assert
        await action.Should()
            .ThrowAsync<ArgumentException>()
            .WithMessage("Invalid alert severity.");

        repository.Verify(
            x => x.CreateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task CreateRuleAsync_InvalidEvaluationSource_ThrowsArgumentException()
    {
        // Arrange
        var repository = new Mock<IAlertRuleRepository>();
        var clock = new Mock<IClock>();

        var service = new AlertRuleService(
            repository.Object,
            clock.Object);

        var rule = new AlertRule
        {
            RuleName = "Invalid Source Rule",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
            Metric = RuleMetric.Temperature,
            Operator = RuleOperator.GreaterThan,
            ThresholdMargin = 8,
            Severity = AlertSeverity.Critical,
            EvaluationSource = (RuleEvaluationSource)999
        };

        // Act
        var action = async () => await service.CreateRuleAsync(rule);

        // Assert
        await action.Should()
            .ThrowAsync<ArgumentException>()
            .WithMessage("Invalid evaluation source.");

        repository.Verify(
            x => x.CreateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task GetActiveRulesAsync_ReturnsRulesFromRepository()
    {
        // Arrange
        var expectedRules = new List<AlertRule>
        {
            new AlertRule
            {
                RuleId = 1,
                RuleName = "High Temperature",
                Code = "TEST_RULE",
                SustainedHours = 1,
                HorizonHours = 24,
                Metric = RuleMetric.Temperature,
                Operator = RuleOperator.GreaterThan,
                ThresholdMargin = 8,
                Severity = AlertSeverity.Critical,
                EvaluationSource = RuleEvaluationSource.Both
            }
        };

        var repository = new Mock<IAlertRuleRepository>();

        repository
            .Setup(x => x.GetActiveRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedRules);

        var clock = new Mock<IClock>();

        var service = new AlertRuleService(repository.Object, clock.Object);

        // Act
        var result = await service.GetActiveRulesAsync();

        // Assert
        result.Should().BeEquivalentTo(expectedRules);

        repository.Verify(
            x => x.GetActiveRulesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }


    [Fact]
    public async Task GetActiveRulesAsync_NoRules_ReturnsEmptyList()
    {
        // Arrange
        var repository = new Mock<IAlertRuleRepository>();

        repository
            .Setup(x => x.GetActiveRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AlertRule>());

        var clock = new Mock<IClock>();

        var service = new AlertRuleService(repository.Object, clock.Object);

        // Act
        var result = await service.GetActiveRulesAsync();

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

}
