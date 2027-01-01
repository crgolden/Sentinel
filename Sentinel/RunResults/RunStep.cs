namespace Sentinel.RunResults;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record RunStep(string Name, StepVerdict Verdict, string? Detail, double? Seconds);
