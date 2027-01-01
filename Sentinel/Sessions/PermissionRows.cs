namespace Sentinel.Sessions;

using Npgsql;

internal static class PermissionRows
{
    private const string SessionId = "session_id";
    private const string Id = "id";
    private const string Tool = "tool";
    private const string Detail = "detail";
    private const string RequestedAt = "requested_at";
    private const string ClosedAt = "closed_at";
    private const string Decision = "decision";
    private const string DecidedAt = "decided_at";

    internal static SessionPermission ToPermission(NpgsqlDataReader reader) => new(
        SessionRows.Get<string>(reader, SessionId),
        SessionRows.Get<string>(reader, Id),
        SessionRows.Get<string>(reader, Tool),
        SessionRows.Get<string>(reader, Detail),
        SessionRows.Get<DateTimeOffset>(reader, RequestedAt),
        SessionRows.Instant(reader, ClosedAt),
        SessionRows.Text(reader, Decision) is { } decision ? Enum.Parse<PermissionDecision>(decision, ignoreCase: true) : null,
        SessionRows.Instant(reader, DecidedAt))
    {
        Signature = SessionRows.Signature(reader),
    };
}
