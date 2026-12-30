namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record MachineOptions(Uri OidcAuthority, Uri SentinelAddress, string ClientId, string Scope);
