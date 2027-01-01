namespace Sentinel.Tests.Unit.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Sentinel.Sessions;

[Trait("Category", "Unit")]
public sealed class SessionStateEndpointsTests
{
    private readonly Mock<IMachineSessionStore> _store = new(MockBehavior.Strict);

    [Fact]
    public async Task ReportAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await SessionStateEndpoints.ReportAsync([], user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }
}
