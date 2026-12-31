namespace Sentinel.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;

internal static class SessionEndpoints
{
    internal const string Route = "/api/agent-sessions";

    internal const string ChangesSegment = "/changes";

    internal const string ActivitySegment = "/activity";

    internal const string CommitMessagesSegment = "/commit-messages";

    internal const string LandedSegment = "/landed";

    private const string ByIdSegment = "/{sessionId}";

    private const string LandSegment = $"{ByIdSegment}{CommitMessagesSegment}/{{commitMessageId}}{LandedSegment}";

    private const string UnstorableValueClass = "22";

    private const string ConstraintViolationClass = "23";

    internal static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Route).RequireAuthorization(AuthorizationPolicies.Sessions).WithMetadata(new SkipStatusCodePagesAttribute());
        group.MapGet(EndpointRoutes.Root, SessionIdsAsync);
        group.MapGet(ChangesSegment, ChangesAsync);
        group.MapGet(ActivitySegment, Activity).DisableHttpMetrics();
        group.MapGet(ByIdSegment, FindAsync);
        group.MapPut(ByIdSegment, UploadAsync);
        group.MapPut(LandSegment, LandAsync);
        return app;
    }

    internal static async Task<IResult> UploadAsync(string sessionId, SessionUpload upload, ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        try
        {
            await store.UploadAsync(machineId, sessionId, upload, cancellationToken);
            return Results.NoContent();
        }
        catch (PostgresException ex) when (IsRefusedContent(ex.SqlState))
        {
            return Results.Problem(ex.ConstraintName ?? ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    internal static async Task<IResult> LandAsync(string sessionId, string commitMessageId, ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        await store.LandAsync(machineId, sessionId, commitMessageId, cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> SessionIdsAsync(ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken) =>
        AuthorizationPolicies.MachineId(user) is { } machineId
            ? Results.Ok(await store.SessionIdsAsync(machineId, cancellationToken))
            : Results.Forbid();

    internal static async Task<IResult> FindAsync(string sessionId, IMachineSessionStore store, OperatorSigner signer, CancellationToken cancellationToken)
    {
        var session = await store.FindAsync(sessionId, cancellationToken);
        return session is null ? Results.NotFound() : Results.Ok(signer.Sign(StoredSession.Of(session)));
    }

    internal static async Task<IResult> ChangesAsync(long after, ClaimsPrincipal user, IMachineSessionStore store, OperatorSigner signer, CancellationToken cancellationToken) =>
        AuthorizationPolicies.MachineId(user) is { } machineId
            ? Results.Ok(signer.Sign(await store.ChangesAsync(machineId, after, cancellationToken)))
            : Results.Forbid();

    internal static bool IsRefusedContent(string sqlState) =>
        sqlState.StartsWith(UnstorableValueClass, StringComparison.Ordinal) || sqlState.StartsWith(ConstraintViolationClass, StringComparison.Ordinal);

    private static ServerSentEventsResult<DateTimeOffset> Activity(SessionActivity activity, IHostApplicationLifetime lifetime) =>
        TypedResults.ServerSentEvents(activity.ListenAsync(lifetime.ApplicationStopping));
}
