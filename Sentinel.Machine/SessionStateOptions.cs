namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionStateOptions(int IntervalSeconds) : OutputOptions(IntervalSeconds);
