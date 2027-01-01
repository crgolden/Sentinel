namespace Sentinel.Sessions;

using Npgsql;

internal static class CommandRows
{
    private const string Id = "id";
    private const string MachineId = "machine_id";
    private const string SessionId = "session_id";
    private const string Action = "action";
    private const string Message = "message";
    private const string RequestedAt = "requested_at";
    private const string TakenAt = "taken_at";
    private const string CompletedAt = "completed_at";
    private const string Outcome = "outcome";
    private const string Detail = "detail";
    private const string Interrupted = "interrupted";

    internal static SessionCommand ToCommand(NpgsqlDataReader reader) => new(
        SessionRows.Get<Guid>(reader, Id),
        SessionRows.Get<string>(reader, MachineId),
        SessionRows.Get<string>(reader, SessionId),
        ToAction(reader),
        SessionRows.Text(reader, Message),
        SessionRows.Get<DateTimeOffset>(reader, RequestedAt),
        SessionRows.Instant(reader, TakenAt),
        SessionRows.Instant(reader, CompletedAt),
        SessionRows.Text(reader, Outcome) is { } outcome ? Enum.Parse<CommandOutcome>(outcome, ignoreCase: true) : null,
        SessionRows.Text(reader, Detail));

    internal static TakenCommand ToTaken(NpgsqlDataReader reader) => new(
        SessionRows.Get<Guid>(reader, Id),
        SessionRows.Get<string>(reader, SessionId),
        ToAction(reader),
        SessionRows.Text(reader, Message),
        SessionRows.Get<bool>(reader, Interrupted));

    private static CommandAction ToAction(NpgsqlDataReader reader) =>
        Enum.Parse<CommandAction>(SessionRows.Get<string>(reader, Action), ignoreCase: true);
}
