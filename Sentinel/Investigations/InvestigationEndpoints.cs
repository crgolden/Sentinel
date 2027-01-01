namespace Sentinel.Investigations;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using Sentinel.Sessions;

internal static class InvestigationEndpoints
{
    internal const string Route = "/api/investigations";

    internal static IEndpointRouteBuilder MapInvestigationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut(Route, ReportAsync).RequireAuthorization(AuthorizationPolicies.Sessions).WithMetadata(new SkipStatusCodePagesAttribute());
        return app;
    }

    internal static async Task<IResult> ReportAsync(IReadOnlyList<Investigation> investigations, ClaimsPrincipal user, IMachineInvestigationStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        try
        {
            await store.ReportAsync(machineId, investigations, cancellationToken);
            return Results.NoContent();
        }
        catch (PostgresException ex) when (SessionEndpoints.IsRefusedContent(ex.SqlState))
        {
            return Results.Problem(ex.ConstraintName ?? ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
