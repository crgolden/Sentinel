namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionDetail(
    SessionSummary Summary,
    IReadOnlyList<SessionQuestion> Questions,
    IReadOnlyList<SessionItem> Items,
    IReadOnlyList<SessionAsk> Asks,
    IReadOnlyList<LogEntry> Log,
    IReadOnlyList<CommitMessage> CommitMessages)
{
    public IReadOnlyList<FileClaim> Claims { get; init; } = [];

    public IReadOnlyList<SessionHandoff> Handoffs { get; init; } = [];

    public IReadOnlyList<SessionReport> Reports { get; init; } = [];

    public IReadOnlyList<SessionPermission> Permissions { get; init; } = [];

    public IReadOnlyList<TimelineEntry> Timeline { get; init; } = [];

    public IReadOnlyList<SessionCommand> Commands { get; init; } = [];
}
