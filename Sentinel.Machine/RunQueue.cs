namespace Sentinel.Machine;

using System.Collections.Immutable;

public sealed record RunQueue(ActiveRun? Active, ImmutableList<QueuedRun> Waiting)
{
    internal static RunQueue Idle { get; } = new(null, []);

    internal QueuedRun? Next => Active is null ? Waiting.FirstOrDefault() : null;

    internal RunQueue After(RunQueueAction action) => WithClock(Changed(action), action.At);

    private static bool IsOf(QueuedRun run, string? sessionId) => string.Equals(run.SessionId, sessionId, StringComparison.Ordinal);

    private static RunQueue WithClock(RunQueue queue, DateTimeOffset at)
    {
        var next = queue.Next;
        return queue with
        {
            Waiting = [.. queue.Waiting.Select(run => run with { HeadSince = ReferenceEquals(run, next) ? run.HeadSince ?? at : null })],
        };
    }

    private RunQueue Changed(RunQueueAction action) => action switch
    {
        { Kind: RunQueueActionKind.Join, SessionId: { } sessionId, Repository: { } repository } => Joined(sessionId, repository, action.At),
        { Kind: RunQueueActionKind.Leave } => Without(action.SessionId),
        { Kind: RunQueueActionKind.Expire } when Waiting.Exists(run => IsOf(run, action.SessionId) && run.HeadSince == action.HeadSince) => Without(action.SessionId),
        { Kind: RunQueueActionKind.Start, Repository: { } repository } => Without(action.SessionId) with { Active = new ActiveRun(action.SessionId, repository, action.At) },
        { Kind: RunQueueActionKind.HandOver } => this with { Active = null },
        _ => this,
    };

    private RunQueue Joined(string sessionId, string repository, DateTimeOffset at)
    {
        var place = Waiting.FindIndex(run => IsOf(run, sessionId));
        return this with
        {
            Waiting = place < 0
                ? Waiting.Add(new QueuedRun(sessionId, repository, at, null))
                : Waiting.SetItem(place, Waiting[place] with { Repository = repository }),
        };
    }

    private RunQueue Without(string? sessionId) => this with { Waiting = Waiting.RemoveAll(run => IsOf(run, sessionId)) };
}
