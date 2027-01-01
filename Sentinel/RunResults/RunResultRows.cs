namespace Sentinel.RunResults;

using System.Text.Json;
using Npgsql;
using Sentinel.Sessions;

internal static class RunResultRows
{
    private const string MachineId = "machine_id";
    private const string Repository = "repository";
    private const string Checkout = "checkout";
    private const string SessionId = "session_id";
    private const string StartedAt = "started_at";
    private const string CompletedAt = "completed_at";
    private const string Verdict = "verdict";
    private const string IsCurrent = "is_current";
    private const string OutdatedBy = "outdated_by";
    private const string Steps = "steps";

    internal static ReportedRun ToReported(NpgsqlDataReader reader) => new(
        SessionRows.Get<string>(reader, MachineId),
        new RunResult(
            SessionRows.Get<string>(reader, Repository),
            SessionRows.Get<string>(reader, Checkout),
            SessionRows.Text(reader, SessionId),
            SessionRows.Get<DateTimeOffset>(reader, StartedAt),
            SessionRows.Instant(reader, CompletedAt),
            Enum.Parse<RunVerdict>(SessionRows.Get<string>(reader, Verdict), ignoreCase: true),
            SessionRows.Get<bool>(reader, IsCurrent),
            SessionRows.Get<string[]>(reader, OutdatedBy),
            JsonSerializer.Deserialize<IReadOnlyList<RunStep>>(SessionRows.Get<string>(reader, Steps), JsonSerializerOptions.Web) ?? []));
}
