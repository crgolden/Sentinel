namespace Sentinel.Tests.Unit.Sessions;

using System.IO;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Sentinel.Sessions;

[Trait("Category", "Unit")]
public sealed class ReportEndpointsTests
{
    private readonly Mock<IMachineSessionStore> _store = new(MockBehavior.Strict);
    private readonly string _sessionId = Generated.NewLettersOnlyToken();
    private readonly string _reportId = Generated.NewLettersOnlyToken();

    [Fact]
    public async Task SaveAsync_NoClientId_ForbidsWithoutWriting()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var result = await ReportEndpoints.SaveAsync(_sessionId, _reportId, Stream.Null, user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(result);
        _store.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(true, typeof(NoContent))]
    [InlineData(false, typeof(NotFound))]
    public async Task SaveAsync_Machine_AnswersWhetherTheReportWasThere(bool saved, Type expected)
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        var content = Generated.NewMessageText();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthorizationPolicies.ClientIdClaimType, machineId)]));
        using var body = new MemoryStream(Encoding.UTF8.GetBytes(content));
        _store.Setup(store => store.SaveReportContentAsync(machineId, _sessionId, _reportId, content, TestContext.Current.CancellationToken)).ReturnsAsync(saved);

        // Act
        var result = await ReportEndpoints.SaveAsync(_sessionId, _reportId, body, user, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType(expected, result);
    }
}
