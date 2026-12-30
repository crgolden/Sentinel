namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionDetail(
    SessionSummary Summary,
    IReadOnlyList<SessionQuestion> Questions,
    IReadOnlyList<SessionItem> Items,
    IReadOnlyList<SessionAsk> Asks,
    IReadOnlyList<LogEntry> Log,
    IReadOnlyList<CommitMessage> CommitMessages);
