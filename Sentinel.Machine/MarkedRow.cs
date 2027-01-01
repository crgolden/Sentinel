namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record MarkedRow(string SessionId, string Id, DateTimeOffset WrittenAt, DateTimeOffset? MarkedAt);
