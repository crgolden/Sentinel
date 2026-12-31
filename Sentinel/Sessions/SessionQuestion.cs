namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionQuestion(
    string SessionId,
    string Id,
    string Question,
    string Context,
    string Recommendation,
    IReadOnlyList<string> Options,
    string Authority,
    DateTimeOffset AskedAt,
    DateTimeOffset? WithdrawnAt,
    string? WithdrawnReason,
    string? Answer,
    DateTimeOffset? AnsweredAt)
{
    public OperatorSignature? Signature { get; init; }

    public bool IsOpen => AnsweredAt is null && WithdrawnAt is null;
}
