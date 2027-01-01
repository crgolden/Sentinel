namespace Sentinel.Sessions;

public sealed record SessionCommand(
    Guid Id,
    string MachineId,
    string SessionId,
    CommandAction Action,
    string? Message,
    DateTimeOffset RequestedAt,
    DateTimeOffset? TakenAt,
    DateTimeOffset? CompletedAt,
    CommandOutcome? Outcome,
    string? Detail);
