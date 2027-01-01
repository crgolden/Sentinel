namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record InvestigationOptions(int IntervalSeconds) : OutputOptions(IntervalSeconds);
