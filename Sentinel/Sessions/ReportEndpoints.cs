namespace Sentinel.Sessions;

using System.IO;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Npgsql;

internal static class ReportEndpoints
{
    internal const string ReportsSegment = "/reports";

    internal const string ContentSegment = "/content";

    private const string ReportContentSegment = $"/{{sessionId}}{ReportsSegment}/{{reportId}}{ContentSegment}";

    internal static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut($"{SessionEndpoints.Route}{ReportContentSegment}", SaveAsync)
            .RequireAuthorization(AuthorizationPolicies.Sessions)
            .WithMetadata(new SkipStatusCodePagesAttribute());
        return app;
    }

    internal static async Task<IResult> SaveAsync(string sessionId, string reportId, Stream body, ClaimsPrincipal user, IMachineSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.MachineId(user) is not { } machineId)
        {
            return Results.Forbid();
        }

        using var reader = new StreamReader(body, Encoding.UTF8);
        var content = await reader.ReadToEndAsync(cancellationToken);
        try
        {
            return await store.SaveReportContentAsync(machineId, sessionId, reportId, content, cancellationToken) ? Results.NoContent() : Results.NotFound();
        }
        catch (PostgresException ex) when (SessionEndpoints.IsRefusedContent(ex.SqlState))
        {
            return Results.Problem(ex.MessageText, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
