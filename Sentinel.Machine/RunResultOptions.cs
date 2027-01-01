namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record RunResultOptions(int IntervalSeconds) : OutputOptions(IntervalSeconds);
