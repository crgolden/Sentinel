namespace Sentinel.Machine;

public sealed record SyncStatus(DateTimeOffset CheckedAt, string? Failure);
