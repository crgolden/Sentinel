namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ReportFinding(string Key, string? Detail);
