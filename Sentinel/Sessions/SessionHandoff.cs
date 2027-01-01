namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionHandoff(
    string SessionId,
    string Id,
    string ToSessionId,
    string Summary,
    string Detail,
    DateTimeOffset HandedAt,
    string? Outcome,
    DateTimeOffset? TakenAt);
