namespace Sentinel.Investigations;

public sealed record InvestigationRun(
    string Id,
    DateTimeOffset QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? Outcome,
    string? SessionId,
    string? Report);
