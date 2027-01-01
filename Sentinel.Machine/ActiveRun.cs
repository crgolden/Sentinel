namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ActiveRun(string? SessionId, string Repository, DateTimeOffset StartedAt);
