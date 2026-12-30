
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using Moq;

namespace ColdWatch.UnitTests;

public class AlertLifecycleServiceTests
{
    [Fact]
    public async Task AcknowledgeAlertAsync_OpenAlert_ChangesStateAndSavesAcknowledgement()
    {
        // Arrange
        var alert = new Alert
        {
            AlertId = 1,
            RoomId = 10,
            RuleId = 2,
            State = AlertState.Open
        };

        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        var unitOfWork = new Mock<IUnitOfWork>();

        var fixedTime = new DateTimeOffset(
            2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        var clock = new Mock<IClock>();
        clock.Setup(x => x.UtcNow).Returns(fixedTime);

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        await service.AcknowledgeAlertAsync(1, 5, "Checked by user");

        // Assert
        Assert.Equal(AlertState.Acknowledged, alert.State);


        repository.Verify(
            x => x.AddAcknowledgementAsync(
                It.Is<AlertAcknowledgement>(a =>
                    a.AlertId == 1 &&
                    a.UserId == 5 &&
                    a.AcknowledgedAt == fixedTime &&
                    a.Note == "Checked by user"),
                It.IsAny<CancellationToken>()),
            Times.Once);

        repository.Verify(
            x => x.UpdateAsync(alert, It.IsAny<CancellationToken>()),
            Times.Once);

        unitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        unitOfWork.Verify(
            x => x.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }


    [Fact]
    public async Task AcknowledgeAlertAsync_AlreadyAcknowledged_ThrowsException()
    {
        // Arrange
        var alert = new Alert
        {
            AlertId = 1,
            State = AlertState.Acknowledged
        };

        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        var unitOfWork = new Mock<IUnitOfWork>();
        var clock = new Mock<IClock>();

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        var action = async () =>
            await service.AcknowledgeAlertAsync(1, 5, "Second acknowledgement");

        // Assert
        await Assert.ThrowsAsync<ColdWatch.Domain.Exceptions.DomainRuleViolationException>(
            action);

        repository.Verify(
            x => x.AddAcknowledgementAsync(
                It.IsAny<AlertAcknowledgement>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        unitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task ResolveAlertAsync_OpenAlert_ChangesStateToResolved()
    {
        // Arrange
        var alert = new Alert
        {
            AlertId = 1,
            State = AlertState.Open
        };

        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        var unitOfWork = new Mock<IUnitOfWork>();

        var fixedTime = new DateTimeOffset(
            2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        var clock = new Mock<IClock>();
        clock.Setup(x => x.UtcNow).Returns(fixedTime);

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        await service.ResolveAlertAsync(1, 5, "Temperature returned to normal");

        // Assert
        Assert.Equal(AlertState.Resolved, alert.State);
        Assert.Equal(fixedTime, alert.ResolvedAt);
        Assert.Equal("Temperature returned to normal", alert.ResolutionReason);

        repository.Verify(
            x => x.UpdateAsync(alert, It.IsAny<CancellationToken>()),
            Times.Once);
    }


    [Fact]
    public async Task ResolveAlertAsync_AlreadyResolved_ThrowsException()
    {
        // Arrange
        var alert = new Alert
        {
            AlertId = 1,
            State = AlertState.Resolved
        };

        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        var unitOfWork = new Mock<IUnitOfWork>();
        var clock = new Mock<IClock>();

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        var action = async () =>
            await service.ResolveAlertAsync(1, 5, "Already resolved");

        // Assert
        await Assert.ThrowsAsync<ColdWatch.Domain.Exceptions.DomainRuleViolationException>(
            action);

        repository.Verify(
            x => x.UpdateAsync(It.IsAny<Alert>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task AcknowledgeAlertAsync_AlertNotFound_ThrowsNotFoundException()
    {
        // Arrange
        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Alert?)null);

        var unitOfWork = new Mock<IUnitOfWork>();
        var clock = new Mock<IClock>();

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        var action = async () =>
            await service.AcknowledgeAlertAsync(999, 5, "Test");

        // Assert
        await Assert.ThrowsAsync<ColdWatch.Domain.Exceptions.NotFoundException>(
            action);

        unitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task AcknowledgeAlertAsync_InvalidUserId_ThrowsDomainRuleViolationException()
    {
        // Arrange
        var repository = new Mock<IAlertRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var clock = new Mock<IClock>();

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        var action = async () =>
            await service.AcknowledgeAlertAsync(1, 0, "Test");

        // Assert
        await Assert.ThrowsAsync<ColdWatch.Domain.Exceptions.DomainRuleViolationException>(
            action);

        repository.Verify(
            x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task AcknowledgeAlertAsync_UpdateFails_RollsBackTransaction()
    {
        // Arrange
        var alert = new Alert
        {
            AlertId = 1,
            State = AlertState.Open
        };

        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        repository
            .Setup(x => x.UpdateAsync(alert, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database update failed"));

        var unitOfWork = new Mock<IUnitOfWork>();
        var clock = new Mock<IClock>();

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        var action = async () =>
            await service.AcknowledgeAlertAsync(1, 5, "Test");

        // Assert
        await Assert.ThrowsAsync<Exception>(action);

        unitOfWork.Verify(
            x => x.RollbackAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        unitOfWork.Verify(
            x => x.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task ResolveAlertAsync_AcknowledgedAlert_ChangesStateToResolved()
    {
        // Arrange
        var alert = new Alert
        {
            AlertId = 1,
            State = AlertState.Acknowledged
        };

        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        var unitOfWork = new Mock<IUnitOfWork>();

        var fixedTime = new DateTimeOffset(
            2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        var clock = new Mock<IClock>();
        clock.Setup(x => x.UtcNow).Returns(fixedTime);

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        await service.ResolveAlertAsync(1, 5, "Issue fixed");

        // Assert
        Assert.Equal(AlertState.Resolved, alert.State);
        Assert.Equal(fixedTime, alert.ResolvedAt);
        Assert.Equal("Issue fixed", alert.ResolutionReason);

        repository.Verify(
            x => x.UpdateAsync(alert, It.IsAny<CancellationToken>()),
            Times.Once);
    }


    [Fact]
    public async Task ResolveAlertAsync_AlertNotFound_ThrowsNotFoundException()
    {
        // Arrange
        var repository = new Mock<IAlertRepository>();

        repository
            .Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Alert?)null);

        var unitOfWork = new Mock<IUnitOfWork>();
        var clock = new Mock<IClock>();

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        var action = async () =>
            await service.ResolveAlertAsync(999, 5, "Test");

        // Assert
        await Assert.ThrowsAsync<ColdWatch.Domain.Exceptions.NotFoundException>(
            action);

        repository.Verify(
            x => x.UpdateAsync(It.IsAny<Alert>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }


    [Fact]
    public async Task ResolveAlertAsync_InvalidUserId_ThrowsDomainRuleViolationException()
    {
        // Arrange
        var repository = new Mock<IAlertRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var clock = new Mock<IClock>();

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object);

        // Act
        var action = async () =>
            await service.ResolveAlertAsync(1, 0, "Test");

        // Assert
        await Assert.ThrowsAsync<ColdWatch.Domain.Exceptions.DomainRuleViolationException>(
            action);

        repository.Verify(
            x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task AcknowledgeAlertAsync_SavesAcknowledgedAuditEvent()
    {
        var alert = new Alert
        {
            AlertId = 1,
            State = AlertState.Open
        };

        var repository = new Mock<IAlertRepository>();
        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        var unitOfWork = new Mock<IUnitOfWork>();
        var eventRepository = new Mock<IAlertEventRepository>();

        var fixedTime = new DateTimeOffset(
            2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        var clock = new Mock<IClock>();
        clock.Setup(x => x.UtcNow).Returns(fixedTime);

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object,
            eventRepository.Object);

        await service.AcknowledgeAlertAsync(1, 5, "Checked by user");

        Assert.Equal(AlertState.Acknowledged, alert.State);

        eventRepository.Verify(
            x => x.AddAsync(
                It.Is<AlertEvent>(e =>
                    e.AlertId == 1 &&
                    e.EventType == AlertEventType.Acknowledged &&
                    e.OccurredAt == fixedTime &&
                    e.ActorUserId == 5),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ResolveAlertAsync_SavesResolvedAuditEvent()
    {
        var alert = new Alert
        {
            AlertId = 1,
            State = AlertState.Acknowledged
        };

        var repository = new Mock<IAlertRepository>();
        repository
            .Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        var unitOfWork = new Mock<IUnitOfWork>();
        var eventRepository = new Mock<IAlertEventRepository>();

        var fixedTime = new DateTimeOffset(
            2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        var clock = new Mock<IClock>();
        clock.Setup(x => x.UtcNow).Returns(fixedTime);

        var service = new AlertLifecycleService(
            repository.Object,
            unitOfWork.Object,
            clock.Object,
            eventRepository.Object);

        await service.ResolveAlertAsync(1, 5, "Issue fixed");

        Assert.Equal(AlertState.Resolved, alert.State);

        eventRepository.Verify(
            x => x.AddAsync(
                It.Is<AlertEvent>(e =>
                    e.AlertId == 1 &&
                    e.EventType == AlertEventType.Resolved &&
                    e.OccurredAt == fixedTime &&
                    e.ActorUserId == 5),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

}

