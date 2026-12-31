namespace Sentinel.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;

internal static class SessionEndpoints
{
    internal const string Route = "/api/agent-sessions";

    internal const string ChangesSegment = "/changes";

    private const string ByIdSegment = "/{sessionId}";

    private const string ConstraintViolationClass = "23";

    internal static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Route).RequireAuthorization(AuthorizationPolicies.Sessions).WithMetadata(new SkipStatusCodePagesAttribute());
        group.MapGet(ChangesSegment, ChangesAsync);
        group.MapGet(ByIdSegment, FindAsync);
        group.MapPut(ByIdSegment, UploadAsync);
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
        catch (PostgresException ex) when (ex.SqlState.StartsWith(ConstraintViolationClass, StringComparison.Ordinal))
        {
            return Results.Problem(ex.ConstraintName ?? ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    internal static async Task<IResult> FindAsync(string sessionId, IMachineSessionStore store, CancellationToken cancellationToken)
    {
        var session = await store.FindAsync(sessionId, cancellationToken);
        return session is null ? Results.NotFound() : Results.Ok(StoredSession.Of(session));
    }

    internal static async Task<IResult> ChangesAsync(long after, ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken) =>
        AuthorizationPolicies.MachineId(user) is { } machineId
            ? Results.Ok(await store.ChangesAsync(machineId, after, cancellationToken))
            : Results.Forbid();
}
