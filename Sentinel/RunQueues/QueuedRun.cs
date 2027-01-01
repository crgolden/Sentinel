namespace Sentinel.RunQueues;

public sealed record QueuedRun(string SessionId, string Repository, DateTimeOffset JoinedAt, DateTimeOffset? HeadSince);
