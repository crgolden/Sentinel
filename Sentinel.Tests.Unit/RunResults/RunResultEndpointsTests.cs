namespace Sentinel.Tests.Unit.RunResults;

using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Sentinel.RunResults;

[Trait("Category", "Unit")]
public sealed class RunResultEndpointsTests
{
    private readonly Mock<IMachineRunResultStore> _store = new(MockBehavior.Strict);

    [Fact]
    public async Task ReportAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await RunResultEndpoints.ReportAsync([], user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ReportAsync_Machine_StoresTheResultsAsThatMachines()
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        IReadOnlyList<RunResult> results = [];
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthorizationPolicies.ClientIdClaimType, machineId)]));
        _store.Setup(store => store.ReportAsync(machineId, results, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);

        // Act
        var result = await RunResultEndpoints.ReportAsync(results, user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<NoContent>(result);
        _store.VerifyAll();
    }
}
