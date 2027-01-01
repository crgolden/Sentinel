namespace Sentinel.Tests.Unit.Investigations;

using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Sentinel.Investigations;

[Trait("Category", "Unit")]
public sealed class InvestigationEndpointsTests
{
    private readonly Mock<IMachineInvestigationStore> _store = new(MockBehavior.Strict);

    [Fact]
    public async Task ReportAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await InvestigationEndpoints.ReportAsync([], user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ReportAsync_Machine_StoresThemAsThatMachines()
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        IReadOnlyList<Investigation> investigations = [];
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthorizationPolicies.ClientIdClaimType, machineId)]));
        _store.Setup(store => store.ReportAsync(machineId, investigations, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);

        // Act
        var result = await InvestigationEndpoints.ReportAsync(investigations, user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<NoContent>(result);
        _store.VerifyAll();
    }
}
