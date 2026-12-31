namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record CommittedMessage(string SessionId, string Id, DateTimeOffset WrittenAt, DateTimeOffset LandedAt);
