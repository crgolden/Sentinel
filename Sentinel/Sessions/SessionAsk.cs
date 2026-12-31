namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionAsk(
    string SessionId,
    Guid Id,
    string Question,
    DateTimeOffset AskedAt,
    string? Reply,
    DateTimeOffset? RepliedAt)
{
    public OperatorSignature? Signature { get; init; }
}
