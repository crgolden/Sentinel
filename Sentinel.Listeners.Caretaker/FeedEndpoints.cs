namespace Sentinel.Listeners.Caretaker;

using Microsoft.Extensions.Options;

internal static class FeedEndpoints
{
    internal const string ExtensionUri = "urn:crgolden:sentinel:feeds:v1";

    internal const string StatusRoute = "/sentinel/v1/status";

    internal const string ArtifactsRoute = "/sentinel/v1/artifacts";

    internal static void MapFeedEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(StatusRoute, async (IEventStore store, WorkerPulse pulse, IOptions<TextOptions> text, TimeProvider timeProvider, CancellationToken cancellationToken) =>
                StatusFeed.Of(await store.RecentAsync(cancellationToken), pulse.IsSilent, text.Value, timeProvider.GetUtcNow()))
            .RequireAuthorization(CaretakerPolicies.Listeners);
        endpoints.MapGet(ArtifactsRoute, async (IEventStore store, TimeProvider timeProvider, CancellationToken cancellationToken) =>
                ReplyFeed.Of(await store.RecentAsync(cancellationToken), timeProvider.GetUtcNow()))
            .RequireAuthorization(CaretakerPolicies.Listeners);
    }
}
