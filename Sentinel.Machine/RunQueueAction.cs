namespace Sentinel.Machine;

public sealed record RunQueueAction(RunQueueActionKind Kind, string? SessionId, string? Repository, DateTimeOffset? HeadSince, DateTimeOffset At);
