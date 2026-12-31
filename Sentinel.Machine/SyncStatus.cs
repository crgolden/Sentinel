namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SyncStatus(DateTimeOffset CheckedAt, string? Failure, bool Listening, string? ListenerFailure);
