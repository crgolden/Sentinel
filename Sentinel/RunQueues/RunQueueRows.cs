namespace Sentinel.RunQueues;

using Npgsql;
using Sentinel.Sessions;

internal static class RunQueueRows
{
    private const string SessionId = "session_id";
    private const string Repository = "repository";
    private const string JoinedAt = "joined_at";
    private const string HeadSince = "head_since";
    private const string StartedAt = "started_at";

    internal static QueuedRun ToQueued(NpgsqlDataReader reader) => new(
        SessionRows.Get<string>(reader, SessionId),
        SessionRows.Get<string>(reader, Repository),
        SessionRows.Get<DateTimeOffset>(reader, JoinedAt),
        SessionRows.Instant(reader, HeadSince));

    internal static ActiveRun ToActive(NpgsqlDataReader reader) => new(
        SessionRows.Text(reader, SessionId),
        SessionRows.Get<string>(reader, Repository),
        SessionRows.Get<DateTimeOffset>(reader, StartedAt));
}
