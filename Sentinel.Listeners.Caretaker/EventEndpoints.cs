namespace Sentinel.Listeners.Caretaker;

using System.Security.Claims;

internal static class EventEndpoints
{
    internal const string Route = "/events";

    internal const string AlertsSegment = "/alerts";

    internal static void MapEventEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var events = endpoints.MapGroup(Route).RequireAuthorization(CaretakerPolicies.Sources);
        events.MapPost("/", async (EventRequest request, ClaimsPrincipal source, IEventStore store, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Id) || string.IsNullOrWhiteSpace(request.Body))
            {
                return Results.BadRequest();
            }

            await store.AddAsync(Received(source, request), cancellationToken);
            return Results.Accepted();
        });
        events.MapPost(AlertsSegment, async (AlertNotification notification, ClaimsPrincipal source, IEventStore store, CancellationToken cancellationToken) =>
        {
            EventRequest[] firing = [.. notification.Firing()];
            foreach (var request in firing)
            {
                await store.AddAsync(Received(source, request), cancellationToken);
            }

            return Results.Accepted();
        });
    }

    private static NewEvent Received(ClaimsPrincipal source, EventRequest request) => new(
        source.Identity?.Name ?? throw new InvalidOperationException("The event source has no name."),
        request.Id,
        request.Body);
}
