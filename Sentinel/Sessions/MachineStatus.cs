namespace Sentinel.Sessions;

public sealed record MachineStatus(string Id, DateTimeOffset LastSeenAt, string? Problems);
