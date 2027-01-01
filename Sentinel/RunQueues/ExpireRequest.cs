namespace Sentinel.RunQueues;

public sealed record ExpireRequest(DateTimeOffset HeadSince);
