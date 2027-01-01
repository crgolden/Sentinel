namespace Sentinel.Sessions;

public sealed record HeldClaim(string SessionId, string MachineId, DateTimeOffset SessionLastSeenAt, FileClaim Claim);
