namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record OperatorChanges(long Revision, IReadOnlyList<SessionQuestion> Answered, IReadOnlyList<SessionAsk> Asked, IReadOnlyList<CommittedMessage> Committed);
