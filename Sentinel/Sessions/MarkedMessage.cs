namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record MarkedMessage(string SessionId, string Id, DateTimeOffset WrittenAt, DateTimeOffset? MarkedAt);
