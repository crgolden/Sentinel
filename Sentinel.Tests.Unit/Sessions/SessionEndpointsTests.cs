namespace Sentinel.Tests.Unit.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionEndpointsTests : IDisposable
{
    private readonly TelemetryHarness _harness = new();

    private readonly Mock<IMachineSessionStore> _store = new(MockBehavior.Strict);

    [Fact]
    public async Task UploadAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await SessionEndpoints.UploadAsync(Generated.NewLettersOnlyToken(), SessionFixtures.Upload(), user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ChangesAsync_NoClientId_ForbidsWithoutReading()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await SessionEndpoints.ChangesAsync(Generated.NewCount(), user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LandAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await SessionEndpoints.LandAsync(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SessionIdsAsync_NoClientId_ForbidsWithoutReading()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await SessionEndpoints.SessionIdsAsync(user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FindAsync_NoClientId_ForbidsWithoutReading()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await SessionEndpoints.FindAsync(Generated.NewLettersOnlyToken(), user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task MoveAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await SessionEndpoints.MoveAsync(Generated.NewLettersOnlyToken(), user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CheckInAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        using var capture = _harness.Capture(Telemetry.Metrics.MachineCheckInCounterName);
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await MachineStatusEndpoints.CheckInAsync(new MachineReport(null), user, _store.Object, _harness.Telemetry, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        Assert.Empty(capture.Measurements);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CheckInAsync_Machine_IsStoredAndCountedForThatMachine()
    {
        // Arrange
        using var capture = _harness.Capture(Telemetry.Metrics.MachineCheckInCounterName);
        var machineId = Generated.NewLettersOnlyToken();
        var report = new MachineReport(Generated.NewDescription());
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthorizationPolicies.ClientIdClaimType, machineId)]));
        _store.Setup(store => store.CheckInAsync(machineId, report.Problems, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);

        // Act
        var result = await MachineStatusEndpoints.CheckInAsync(report, user, _store.Object, _harness.Telemetry, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<NoContent>(result);
        Assert.Equal(machineId, Assert.Single(capture.Measurements).Tags[Telemetry.Metrics.MachineTagName]);
        _store.VerifyAll();
    }

    [Fact]
    public async Task UploadAsync_Machine_WritesAsThatMachine()
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        var sessionId = Generated.NewLettersOnlyToken();
        var upload = SessionFixtures.Upload();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthorizationPolicies.ClientIdClaimType, machineId)]));
        _store.Setup(store => store.UploadAsync(machineId, sessionId, upload, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);

        // Act
        var result = await SessionEndpoints.UploadAsync(sessionId, upload, user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<NoContent>(result);
        _store.VerifyAll();
    }

    public void Dispose() => _harness.Dispose();
}
