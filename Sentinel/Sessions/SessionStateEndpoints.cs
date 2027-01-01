namespace Sentinel.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;

internal static class SessionStateEndpoints
{
    internal const string Route = "/api/session-states";

    internal static IEndpointRouteBuilder MapSessionStateEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut(Route, ReportAsync).RequireAuthorization(AuthorizationPolicies.Sessions).WithMetadata(new SkipStatusCodePagesAttribute());
        return app;
    }

    internal static async Task<IResult> ReportAsync(IReadOnlyList<SessionState> states, ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        try
        {
            await store.ReportStatesAsync(machineId, states, cancellationToken);
            return Results.NoContent();
        }
        catch (PostgresException ex) when (SessionEndpoints.IsRefusedContent(ex.SqlState))
        {
            return Results.Problem(ex.ConstraintName ?? ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
