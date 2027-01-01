namespace Sentinel.Sessions;

using System.Text.Json;
using Npgsql;

internal static class SessionRows
{
    private const string Id = "id";
    private const string MachineId = "machine_id";
    private const string MachineLastSeenAt = "machine_last_seen_at";
    private const string MachineProblems = "machine_problems";
    private const string Problems = "problems";
    private const string Goal = "goal";
    private const string GoalAskedAt = "goal_asked_at";
    private const string AskedInChat = "asked_in_chat";
    private const string StartedAt = "started_at";
    private const string LastSeenAt = "last_seen_at";
    private const string EndedAt = "ended_at";
    private const string StoppedAt = "stopped_at";
    private const string OpenItems = "open_items";
    private const string OpenQuestions = "open_questions";
    private const string OpenPermissions = "open_permissions";
    private const string Timeline = "timeline";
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
    private const string ReadAt = "read_at";
    private const string LoggedAt = "logged_at";
    private const string Evidence = "evidence";
    private const string Message = "message";
    private const string Ready = "ready";
    private const string WrittenAt = "written_at";
    private const string LandedAt = "landed_at";
    private const string MarkedAt = "marked_at";
    private const string Signed = "signed";
    private const string SignatureValue = "signature";

    internal static SessionSummary ToSummary(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Get<string>(reader, MachineId),
        Text(reader, Goal),
        Get<DateTimeOffset>(reader, StartedAt),
        Get<DateTimeOffset>(reader, LastSeenAt),
        Instant(reader, EndedAt),
        Instant(reader, StoppedAt),
        Get<long>(reader, OpenItems),
        Get<long>(reader, OpenQuestions),
        Get<long>(reader, OpenPermissions),
        new MachineStatus(Get<string>(reader, MachineId), Get<DateTimeOffset>(reader, MachineLastSeenAt), Text(reader, MachineProblems)))
    {
        GoalAskedAt = Instant(reader, GoalAskedAt),
    };

    internal static MachineStatus ToMachine(NpgsqlDataReader reader) => new(
        Get<string>(reader, Id),
        Get<DateTimeOffset>(reader, LastSeenAt),
        Text(reader, Problems));

    internal static IReadOnlyList<TimelineEntry> ToTimeline(NpgsqlDataReader reader) =>
        JsonSerializer.Deserialize<IReadOnlyList<TimelineEntry>>(Get<string>(reader, Timeline), JsonSerializerOptions.Web) ?? [];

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
        Instant(reader, AnsweredAt))
    {
        Signature = Signature(reader),
    };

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
        Instant(reader, RepliedAt))
    {
        Signature = Signature(reader),
    };

    internal static SessionAsk ToShownAsk(NpgsqlDataReader reader) => ToAsk(reader) with
    {
        ReadAt = Instant(reader, ReadAt),
        Source = Get<bool>(reader, AskedInChat) ? AskSource.Chat : AskSource.Page,
    };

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
        Instant(reader, LandedAt))
    {
        MarkedAt = Instant(reader, MarkedAt),
    };

    internal static CommittedMessage ToCommitted(NpgsqlDataReader reader) => new(
        Get<string>(reader, SessionId),
        Get<string>(reader, Id),
        Get<DateTimeOffset>(reader, WrittenAt),
        Get<DateTimeOffset>(reader, LandedAt));

    internal static MarkedMessage ToMarked(NpgsqlDataReader reader) => new(
        Get<string>(reader, SessionId),
        Get<string>(reader, Id),
        Get<DateTimeOffset>(reader, WrittenAt),
        Instant(reader, MarkedAt));

    internal static T Get<T>(NpgsqlDataReader reader, string column) => reader.GetFieldValue<T>(reader.GetOrdinal(column));

    internal static string? Text(NpgsqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Get<string>(reader, column);

    internal static DateTimeOffset? Instant(NpgsqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Get<DateTimeOffset>(reader, column);

    internal static OperatorSignature? Signature(NpgsqlDataReader reader) =>
        Text(reader, Signed) is { } signed ? new OperatorSignature(signed, Get<string>(reader, SignatureValue)) : null;

    private static JsonElement Json(NpgsqlDataReader reader, string column) =>
        JsonElement.Parse(Get<string>(reader, column));
}
