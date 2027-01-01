namespace Sentinel.Sessions;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;

internal static class MachineStatusEndpoints
{
    internal const string Route = "/api/machine-status";

    internal static IEndpointRouteBuilder MapMachineStatusEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut(Route, CheckInAsync).RequireAuthorization(AuthorizationPolicies.Sessions).WithMetadata(new SkipStatusCodePagesAttribute());
        return app;
    }

    internal static async Task<IResult> CheckInAsync(MachineReport report, ClaimsPrincipal user, IMachineSessionStore store, Telemetry telemetry, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        try
        {
            await store.CheckInAsync(machineId, report.Problems, cancellationToken);
            telemetry.MachineCheckedIn(machineId);
            return Results.NoContent();
        }
        catch (PostgresException ex) when (SessionEndpoints.IsRefusedContent(ex.SqlState))
        {
            return Results.Problem(ex.ConstraintName ?? ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
