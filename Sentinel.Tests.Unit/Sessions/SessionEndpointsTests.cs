namespace Sentinel.Tests.Unit.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionEndpointsTests : IDisposable
{
    private readonly OperatorSigner _signer = new(OperatorKeys.NewPrivateKey());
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
        var result = await SessionEndpoints.ChangesAsync(Generated.NewCount(), user, _store.Object, _signer, TestContext.Current.CancellationToken);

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

    public void Dispose() => _signer.Dispose();
}
