namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record OperatorChanges(long Revision, IReadOnlyList<SessionQuestion> Answered, IReadOnlyList<SessionAsk> Asked, IReadOnlyList<CommittedMessage> Committed)
{
    public IReadOnlyList<MarkedMessage> Marked { get; init; } = [];

    public IReadOnlyList<SessionHandoff> Handoffs { get; init; } = [];

    public IReadOnlyList<SessionPermission> Decided { get; init; } = [];
}
