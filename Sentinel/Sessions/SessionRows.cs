namespace Sentinel.Sessions;

using System.Text.Json;
using Npgsql;

internal static class SessionRows
{
    private const string Id = "id";
    private const string MachineId = "machine_id";
    private const string Goal = "goal";
    private const string StartedAt = "started_at";
    private const string LastSeenAt = "last_seen_at";
    private const string EndedAt = "ended_at";
    private const string OpenItems = "open_items";
    private const string OpenQuestions = "open_questions";
    private const string SessionId = "session_id";
    private const string Question = "question";
    private const string Context = "context";
    private const string Recommendation = "recommendation";
    private const string Options = "options";
    private const string Authority = "authority";
    private const string AskedAt = "asked_at";
    private const string WithdrawnAt = "withdrawn_at";
    private const string WithdrawnReason = "withdrawn_reason";
    private const string Answer = "answer";
    private const string AnsweredAt = "answered_at";
    private const string Repository = "repository";
    private const string Summary = "summary";
    private const string State = "state";
    private const string QuestionId = "question_id";
    private const string Detail = "detail";
    private const string UpdatedAt = "updated_at";
    private const string Reply = "reply";
    private const string RepliedAt = "replied_at";
    private const string LoggedAt = "logged_at";
    private const string Evidence = "evidence";
    private const string Message = "message";
    private const string Ready = "ready";
    private const string WrittenAt = "written_at";
    private const string LandedAt = "landed_at";

    internal static SessionSummary ToSummary(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Get<string>(reader, MachineId),
        Text(reader, Goal),
        Get<DateTimeOffset>(reader, StartedAt),
        Get<DateTimeOffset>(reader, LastSeenAt),
        Instant(reader, EndedAt),
        Get<long>(reader, OpenItems),
        Get<long>(reader, OpenQuestions));

    internal static SessionQuestion ToQuestion(NpgsqlDataReader reader) => new(
        Get<string>(reader, SessionId),
        Get<string>(reader, Id),
        Get<string>(reader, Question),
        Get<string>(reader, Context),
        Get<string>(reader, Recommendation),
        Get<string[]>(reader, Options),
        Get<string>(reader, Authority),
        Get<DateTimeOffset>(reader, AskedAt),
        Instant(reader, WithdrawnAt),
        Text(reader, WithdrawnReason),
        Text(reader, Answer),
        Instant(reader, AnsweredAt));

    internal static SessionItem ToItem(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Text(reader, Repository),
        Get<string>(reader, Summary),
        Enum.Parse<ItemState>(Get<string>(reader, State), ignoreCase: true),
        Text(reader, QuestionId),
        Json(reader, Detail),
        Get<DateTimeOffset>(reader, UpdatedAt));

    internal static SessionAsk ToAsk(NpgsqlDataReader reader) => new(
        Get<string>(reader, SessionId),
        Get<Guid>(reader, Id),
        Get<string>(reader, Question),
        Get<DateTimeOffset>(reader, AskedAt),
        Text(reader, Reply),
        Instant(reader, RepliedAt));

    internal static string ToSessionId(NpgsqlDataReader reader) => Get<string>(reader, Id);

    internal static LogEntry ToLogEntry(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Get<DateTimeOffset>(reader, LoggedAt),
        Get<string>(reader, Summary),
        Get<string>(reader, Evidence));

    internal static CommitMessage ToCommitMessage(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Get<string>(reader, Repository),
        Get<string>(reader, Message),
        Get<bool>(reader, Ready),
        Json(reader, Detail),
        Get<DateTimeOffset>(reader, WrittenAt),
        Instant(reader, LandedAt));

    internal static CommittedMessage ToCommitted(NpgsqlDataReader reader) => new(
        Get<string>(reader, SessionId),
        Get<string>(reader, Id),
        Get<DateTimeOffset>(reader, WrittenAt),
        Get<DateTimeOffset>(reader, LandedAt));

    private static T Get<T>(NpgsqlDataReader reader, string column) => reader.GetFieldValue<T>(reader.GetOrdinal(column));

    private static string? Text(NpgsqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Get<string>(reader, column);

    private static DateTimeOffset? Instant(NpgsqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Get<DateTimeOffset>(reader, column);

    private static JsonElement Json(NpgsqlDataReader reader, string column) =>
        JsonElement.Parse(Get<string>(reader, column));
}
