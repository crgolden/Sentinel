namespace Sentinel.Sessions;

using System.Text.Json;
using Npgsql;
using static Sentinel.Sessions.SessionRows;

internal static class BoardRows
{
    private const string Id = "id";
    private const string SessionId = "session_id";
    private const string MachineId = "machine_id";
    private const string LastSeenAt = "last_seen_at";
    private const string Repository = "repository";
    private const string Paths = "paths";
    private const string ClaimedAt = "claimed_at";
    private const string ReleasedAt = "released_at";
    private const string ReceiverId = "to_session_id";
    private const string Summary = "summary";
    private const string Detail = "detail";
    private const string HandedAt = "handed_at";
    private const string Outcome = "outcome";
    private const string TakenAt = "taken_at";
    private const string Kind = "kind";
    private const string Title = "title";
    private const string ProducedAt = "produced_at";
    private const string Findings = "findings";
    private const string Content = "content";

    internal static FileClaim ToClaim(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Get<string>(reader, Repository),
        Get<string[]>(reader, Paths),
        Get<DateTimeOffset>(reader, ClaimedAt),
        Instant(reader, ReleasedAt));

    internal static HeldClaim ToHeldClaim(NpgsqlDataReader reader) => new(Get<string>(reader, SessionId), Get<string>(reader, MachineId), Get<DateTimeOffset>(reader, LastSeenAt), ToClaim(reader));

    internal static SessionHandoff ToHandoff(NpgsqlDataReader reader) => new(
        Get<string>(reader, SessionId),
        Get<string>(reader, Id),
        Get<string>(reader, ReceiverId),
        Get<string>(reader, Summary),
        Get<string>(reader, Detail),
        Get<DateTimeOffset>(reader, HandedAt),
        Text(reader, Outcome),
        Instant(reader, TakenAt));

    internal static SessionReport ToReport(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Get<string>(reader, Kind),
        Get<string>(reader, Title),
        Get<string>(reader, Summary),
        Get<DateTimeOffset>(reader, ProducedAt))
    {
        Findings = JsonSerializer.Deserialize<IReadOnlyList<ReportFinding>>(Get<string>(reader, Findings), JsonSerializerOptions.Web),
    };

    internal static ListedReport ToListedReport(NpgsqlDataReader reader) => new(
        Get<string>(reader, SessionId),
        Get<string>(reader, MachineId),
        ToReport(reader));

    internal static string ToContent(NpgsqlDataReader reader) => Get<string>(reader, Content);
}
