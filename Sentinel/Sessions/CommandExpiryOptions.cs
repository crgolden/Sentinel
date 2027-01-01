namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record CommandExpiryOptions(int ExpireAfterMinutes, int IntervalSeconds);
