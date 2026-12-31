namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record CommittedRow(string SessionId, string Id, DateTimeOffset WrittenAt, DateTimeOffset LandedAt);
