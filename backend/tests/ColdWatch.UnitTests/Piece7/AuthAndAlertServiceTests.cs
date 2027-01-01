using ColdWatch.Application.Alerts.Dtos;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Auth.Dtos;
using ColdWatch.Application.Auth.Interfaces;
using ColdWatch.Application.Auth.Services;
using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.Common.Models;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Enums;
using ColdWatch.Domain.Exceptions;
using FluentAssertions;
using Moq;

namespace ColdWatch.UnitTests.Piece7;

public class AuthAndAlertServiceTests
{
    [Fact]
    public async Task LoginAsync_ReturnsNull_WhenPasswordInvalidOrUserInactive()
    {
        var users = new Mock<IUserRepository>();
        var hasher = new Mock<IPasswordHasher>();
        var tokens = new Mock<IJwtTokenService>();
        users.Setup(u => u.GetByUsernameAsync("alice", default)).ReturnsAsync(new AppUser
        {
            Id = 5, Username = "alice", PasswordHash = "hash", Role = RoleType.Operator, IsActive = true
        });
        hasher.Setup(h => h.Verify("wrong", "hash")).Returns(false);

        var sut = new AuthService(users.Object, hasher.Object, tokens.Object);

        (await sut.LoginAsync(new LoginRequest("alice", "wrong"))).Should().BeNull();
    }

    [Fact]
    public async Task LoginAsync_IssuesTokenWithLocationScope_ForNonAdmin()
    {
        var users = new Mock<IUserRepository>();
        var hasher = new Mock<IPasswordHasher>();
        var tokens = new Mock<IJwtTokenService>();
        users.Setup(u => u.GetByUsernameAsync("op1", default)).ReturnsAsync(new AppUser
        {
            Id = 2, Username = "op1", PasswordHash = "hash", Role = RoleType.Operator, IsActive = true
        });
        hasher.Setup(h => h.Verify("secret123", "hash")).Returns(true);
        users.Setup(u => u.GetAllowedLocationIdsAsync(2, default)).ReturnsAsync(new[] { 10, 11 });
        tokens.Setup(t => t.GenerateToken(2, RoleType.Operator, It.IsAny<IEnumerable<int>>(), null))
            .Returns("jwt-token");

        var sut = new AuthService(users.Object, hasher.Object, tokens.Object);

        var result = await sut.LoginAsync(new LoginRequest("op1", "secret123"));

        result.Should().NotBeNull();
        result!.Token.Should().Be("jwt-token");
        result.Role.Should().Be(RoleType.Operator);
    }

    [Fact]
    public async Task UserService_CreateAsync_RequiresLocationForOperator()
    {
        var users = new Mock<IUserRepository>();
        var hasher = new Mock<IPasswordHasher>();
        var sut = new UserService(users.Object, hasher.Object);

        Func<Task> act = () => sut.CreateAsync(new CreateUserRequest("newop", "password123", RoleType.Operator, null, null));

        await act.Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors != null && ex.Errors.ContainsKey("locationId"));
    }

    [Theory]
    [InlineData("Heat", 3, 5, 40, 42, null, null, null, true)]
    [InlineData("Heat", 3, 5, 40, 30, null, null, null, false)]
    [InlineData("Cold", 2, 5, 40, 6, null, null, null, true)]
    [InlineData("Cold", 2, 5, 40, 15, null, null, null, false)]
    [InlineData("HumidHigh", 10, null, null, null, 30, 70, 82, true)]
    [InlineData("HumidHigh", 10, null, null, null, 30, 70, 75, false)]
    [InlineData("HumidLow", 10, null, null, null, 80, 95, 68, true)]
    [InlineData("HumidLow", 10, null, null, null, 80, 95, 75, false)]
    public void AlertResolveRules_ChecksTemperatureAndHumidityConditions(
        string condition, decimal margin,
        int? ambientMin, int? ambientMax, int? latestTemp,
        int? minHum, int? maxHum, int? latestHum,
        bool expected)
    {
        AlertResolveRules.IsStillOutOfRange(
            condition,
            margin,
            ambientMin,
            ambientMax,
            latestTemp,
            minHum,
            maxHum,
            latestHum)
            .Should().Be(expected);
    }

    [Fact]
    public async Task AlertQueryService_ListAsync_ThrowsForbidden_WhenRequestingOutOfScopeLocation()
    {
        var repo = new Mock<IAlertQueryRepository>();
        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(DateTimeOffset.UtcNow);
        var sut = new AlertQueryService(repo.Object, clock.Object);

        var scope = new AlertAccessScope(IsAdmin: false, LocationIds: new[] { 1 });
        Func<Task> act = () => sut.ListAsync(new AlertQuery { LocationId = 99 }, scope);

        await act.Should().ThrowAsync<ForbiddenScopeException>();
    }

    [Fact]
    public async Task AlertQueryService_ListAsync_ClampsPageSize()
    {
        var repo = new Mock<IAlertQueryRepository>();
        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(DateTimeOffset.UtcNow);
        repo.Setup(r => r.QueryAsync(It.IsAny<AlertQuery>(), It.IsAny<AlertAccessScope>(), It.IsAny<DateTimeOffset>(), default))
            .ReturnsAsync(new PagedResult<AlertListItemDto>([], 1, 100, 0));
        var sut = new AlertQueryService(repo.Object, clock.Object);

        await sut.ListAsync(new AlertQuery { Page = 0, PageSize = 500 }, new AlertAccessScope(true, []));

        repo.Verify(r => r.QueryAsync(
            It.Is<AlertQuery>(q => q.Page == 1 && q.PageSize == AlertQueryService.MaxPageSize),
            It.IsAny<AlertAccessScope>(),
            It.IsAny<DateTimeOffset>(),
            default), Times.Once);
    }
}
