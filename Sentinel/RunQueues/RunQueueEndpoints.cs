namespace Sentinel.RunQueues;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using Sentinel.Sessions;

internal static class RunQueueEndpoints
{
    internal const string Route = "/api/run-queue";

    internal const string WaitingSegment = "/waiting";

    internal const string ActiveSegment = "/active";

    internal const string ExpireSegment = "/expire";

    private const string WaitingRunSegment = $"{WaitingSegment}/{{sessionId}}";

    internal static IEndpointRouteBuilder MapRunQueueEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Route).RequireAuthorization(AuthorizationPolicies.Sessions).WithMetadata(new SkipStatusCodePagesAttribute());
        group.MapGet(EndpointRoutes.Root, FindAsync);
        group.MapPut(WaitingRunSegment, JoinAsync);
        group.MapDelete(WaitingRunSegment, LeaveAsync);
        group.MapPost($"{WaitingRunSegment}{ExpireSegment}", ExpireAsync);
        group.MapPut(ActiveSegment, StartAsync);
        group.MapDelete(ActiveSegment, HandOverAsync);
        return app;
    }

    internal static Task<IResult> FindAsync(ClaimsPrincipal user, IMachineRunQueueStore store, CancellationToken cancellationToken) =>
        AsMachineAsync(user, machineId => store.FindAsync(machineId, cancellationToken));

    internal static Task<IResult> JoinAsync(string sessionId, JoinRequest request, ClaimsPrincipal user, IMachineRunQueueStore store, CancellationToken cancellationToken) =>
        AsMachineAsync(user, machineId => store.JoinAsync(machineId, sessionId, request.Repository, cancellationToken));

    internal static Task<IResult> LeaveAsync(string sessionId, ClaimsPrincipal user, IMachineRunQueueStore store, CancellationToken cancellationToken) =>
        AsMachineAsync(user, machineId => store.LeaveAsync(machineId, sessionId, cancellationToken));

    internal static Task<IResult> ExpireAsync(string sessionId, ExpireRequest request, ClaimsPrincipal user, IMachineRunQueueStore store, CancellationToken cancellationToken) =>
        AsMachineAsync(user, machineId => store.ExpireAsync(machineId, sessionId, request.HeadSince, cancellationToken));

    internal static Task<IResult> StartAsync(ActiveRun run, ClaimsPrincipal user, IMachineRunQueueStore store, CancellationToken cancellationToken) =>
        AsMachineAsync(user, machineId => store.StartAsync(machineId, run, cancellationToken));

    internal static Task<IResult> HandOverAsync(ClaimsPrincipal user, IMachineRunQueueStore store, CancellationToken cancellationToken) =>
        AsMachineAsync(user, machineId => store.HandOverAsync(machineId, cancellationToken));

    private static async Task<IResult> AsMachineAsync(ClaimsPrincipal user, Func<string, Task<RunQueue>> act)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        try
        {
            return Results.Ok(await act(machineId));
        }
        catch (PostgresException ex) when (SessionEndpoints.IsRefusedContent(ex.SqlState))
        {
            return Results.Problem(ex.ConstraintName ?? ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
