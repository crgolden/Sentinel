namespace Sentinel.RunQueues;

public sealed record ActiveRun(string? SessionId, string Repository, DateTimeOffset StartedAt);
