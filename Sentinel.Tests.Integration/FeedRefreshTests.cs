namespace Sentinel.Tests.Integration;

using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Feeds;
using Sentinel.Listeners;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class FeedRefreshTests(SentinelWebApplicationFactory factory)
{
    [Fact]
    public async Task RefreshAll_OnlineListeners_CachesStatusArtifactsAndTheCaretakersBoard()
    {
        await factory.Hosted<ListenerRefreshService>().RefreshAllAsync(TestContext.Current.CancellationToken);

        await factory.Hosted<FeedRefreshService>().RefreshAllAsync(TestContext.Current.CancellationToken);

        var reader = factory.Services.GetRequiredService<IFeedReader>();
        var expectedStatus = JsonElement.Parse(factory.Feeds.Status).GetProperty(SessionUploads.JsonName(nameof(ListenerStatusFeed.Summary))).GetString();
        Assert.Equal(expectedStatus, (await reader.GetStatusAsync(factory.ToolListenerId))?.Summary);
        Assert.Single((await reader.GetArtifactsAsync(factory.ToolListenerId))?.Items ?? []);
        Assert.Single((await reader.GetBoardAsync(factory.CaretakerListenerId))?.Sessions ?? []);
        Assert.Null(await reader.GetBoardAsync(factory.ToolListenerId));
    }

    [Fact]
    public async Task RefreshAll_FeedRequests_CarryTheClientCredentialsToken()
    {
        await factory.Hosted<ListenerRefreshService>().RefreshAllAsync(TestContext.Current.CancellationToken);

        await factory.Hosted<FeedRefreshService>().RefreshAllAsync(TestContext.Current.CancellationToken);

        Assert.False(factory.ToolListener.ReceivedUnauthorizedRequest);
        Assert.True(factory.TokenEndpoint.Requests > 0);
    }
}
