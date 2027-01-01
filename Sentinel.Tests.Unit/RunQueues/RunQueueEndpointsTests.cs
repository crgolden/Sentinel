namespace Sentinel.Tests.Unit.RunQueues;

using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Sentinel.RunQueues;

[Trait("Category", "Unit")]
public sealed class RunQueueEndpointsTests
{
    private readonly Mock<IMachineRunQueueStore> _store = new(MockBehavior.Strict);

    [Fact]
    public async Task JoinAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await RunQueueEndpoints.JoinAsync(Generated.NewLettersOnlyToken(), new JoinRequest(Generated.NewDisplayName()), user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task JoinAsync_Machine_JoinsThatMachinesQueueAndAnswersIt()
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        var sessionId = Generated.NewLettersOnlyToken();
        var repository = Generated.NewDisplayName();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthorizationPolicies.ClientIdClaimType, machineId)]));
        var queue = new RunQueue(machineId, null, [new QueuedRun(sessionId, repository, Generated.NewUtcTimestamp(), null)]);
        _store.Setup(store => store.JoinAsync(machineId, sessionId, repository, TestContext.Current.CancellationToken)).ReturnsAsync(queue);

        // Act
        var result = await RunQueueEndpoints.JoinAsync(sessionId, new JoinRequest(repository), user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.Same(queue, Assert.IsType<Ok<RunQueue>>(result).Value);
    }
}
