namespace Sentinel.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;

internal static class CommandEndpoints
{
    internal const string Route = "/api/session-commands";

    internal const string TakeSegment = "/take";

    internal const string OutcomeSegment = "/outcome";

    internal static IEndpointRouteBuilder MapCommandEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Route).RequireAuthorization(AuthorizationPolicies.Sessions).WithMetadata(new SkipStatusCodePagesAttribute());
        group.MapPost(TakeSegment, TakeAsync);
        group.MapPut($"/{{commandId:guid}}{OutcomeSegment}", CompleteAsync);
        return app;
    }

    internal static async Task<IResult> TakeAsync(ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        return await store.TakeCommandAsync(machineId, cancellationToken) is { } command ? Results.Ok(command) : Results.NoContent();
    }

    internal static async Task<IResult> CompleteAsync(Guid commandId, CommandReport report, ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        try
        {
            await store.CompleteCommandAsync(machineId, commandId, report, cancellationToken);
            return Results.NoContent();
        }
        catch (PostgresException ex) when (SessionEndpoints.IsRefusedContent(ex.SqlState))
        {
            return Results.Problem(ex.ConstraintName ?? ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
