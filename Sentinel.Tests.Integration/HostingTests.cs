namespace Sentinel.Tests.Integration;

using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Sentinel.Components.Shared;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class HostingTests(SentinelWebApplicationFactory factory)
{
    [Fact]
    public async Task Health_ReturnsExactlyHealthy()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(EndpointRoutes.Health, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(nameof(HealthStatus.Healthy), await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ping_ReturnsOkWithoutSignIn()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(EndpointRoutes.Ping, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnknownAddress_AnswersNotFoundWithAPage()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(Generated.NewLettersOnlyToken(), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(ElementIds.NotFoundPage, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Stylesheet_ServedWithoutSignIn_HoldsTheThemeAndThePagesClasses()
    {
        using var client = factory.CreateClient();

        var styles = await client.GetStringAsync(IntegrationConstants.Stylesheet, TestContext.Current.CancellationToken);

        Assert.Contains(IntegrationConstants.ThemeToken, styles, StringComparison.Ordinal);
        Assert.Contains($".{DisplayMapper.Success}", styles, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectionScript_ServedWithoutSignIn_KnowsThePagesNotices()
    {
        using var client = factory.CreateClient();

        var script = await client.GetStringAsync(IntegrationConstants.ConnectionScript, TestContext.Current.CancellationToken);

        Assert.Contains(ElementIds.ConnectionNotice, script, StringComparison.Ordinal);
        Assert.Contains(ElementIds.ReconnectNotice, script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dashboard_WithoutSignIn_IsChallenged()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Dashboard_SignedInWithoutOperatorRole_IsForbidden()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, Generated.NewUserId().ToString());

        var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Dashboard_SignedInOperator_RendersEveryListenerTile()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, Generated.NewUserId().ToString());
        client.DefaultRequestHeaders.Add(IntegrationConstants.RoleHeader, AuthorizationPolicies.OperatorRole);

        var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains(DisplayMapper.ElementId(ElementIds.ListenerTile, factory.ToolListenerId), body, StringComparison.Ordinal);
        Assert.Contains(DisplayMapper.ElementId(ElementIds.ListenerTile, factory.CaretakerListenerId), body, StringComparison.Ordinal);
        Assert.Contains(ElementIds.ConnectedContent, body, StringComparison.Ordinal);
        Assert.Contains(ElementIds.ConnectionNotice, body, StringComparison.Ordinal);
        Assert.Contains(ElementIds.FrameworkErrorNotice, body, StringComparison.Ordinal);
        Assert.Contains(ElementIds.ReconnectNotice, body, StringComparison.Ordinal);
    }
}
