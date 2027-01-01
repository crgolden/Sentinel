namespace Sentinel.Investigations;

using System.Text.Json;
using Npgsql;
using Sentinel.Sessions;

internal static class InvestigationRows
{
    private const string MachineId = "machine_id";
    private const string Id = "id";
    private const string Summary = "summary";
    private const string Status = "status";
    private const string Application = "application";
    private const string Cause = "cause";
    private const string ClosedReason = "closed_reason";
    private const string OpenedAt = "opened_at";
    private const string ChangedAt = "changed_at";
    private const string Runs = "runs";
    private const string Draft = "draft";

    internal static ReportedInvestigation ToReported(NpgsqlDataReader reader) => new(
        SessionRows.Get<string>(reader, MachineId),
        new Investigation(
            SessionRows.Get<string>(reader, Id),
            SessionRows.Get<string>(reader, Summary),
            Enum.Parse<InvestigationStatus>(SessionRows.Get<string>(reader, Status)),
            SessionRows.Text(reader, Application),
            SessionRows.Text(reader, Cause),
            SessionRows.Text(reader, ClosedReason),
            SessionRows.Get<DateTimeOffset>(reader, OpenedAt),
            SessionRows.Get<DateTimeOffset>(reader, ChangedAt),
            JsonSerializer.Deserialize<IReadOnlyList<InvestigationRun>>(SessionRows.Get<string>(reader, Runs), JsonSerializerOptions.Web) ?? [],
            SessionRows.Text(reader, Draft) is { } draft ? JsonSerializer.Deserialize<InvestigationDraft>(draft, JsonSerializerOptions.Web) : null));
}
