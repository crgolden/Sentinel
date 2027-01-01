namespace Sentinel.Listeners.Caretaker;

using Npgsql;

internal static class EventRows
{
    private const string Id = "id";
    private const string Source = "source";
    private const string SourceId = "source_id";
    private const string Body = "body";
    private const string SessionId = "session_id";
    private const string State = "state";
    private const string Attempts = "attempts";
    private const string FinishedAt = "finished_at";
    private const string QuestionId = "question_id";
    private const string Reply = "reply";
    private const string Failure = "failure";
    private const string ReceivedAt = "received_at";

    internal static CaretakerEvent ToEvent(NpgsqlDataReader reader) => new(
        Get<long>(reader, Id),
        Get<string>(reader, Source),
        Get<string>(reader, SourceId),
        Get<string>(reader, Body),
        Get<Guid>(reader, SessionId),
        Enum.Parse<EventState>(Get<string>(reader, State), true),
        Get<int>(reader, Attempts),
        reader.IsDBNull(reader.GetOrdinal(FinishedAt)) ? null : Get<DateTimeOffset>(reader, FinishedAt),
        OptionalText(reader, QuestionId),
        OptionalText(reader, Reply),
        OptionalText(reader, Failure),
        Get<DateTimeOffset>(reader, ReceivedAt));

    private static T Get<T>(NpgsqlDataReader reader, string column) => reader.GetFieldValue<T>(reader.GetOrdinal(column));

    private static string? OptionalText(NpgsqlDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Get<string>(reader, column);
}
