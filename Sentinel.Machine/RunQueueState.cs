namespace Sentinel.Machine;

using System.Collections.Immutable;

public sealed record RunQueueState(RunQueue Confirmed, ImmutableList<RunQueueAction> Unsent)
{
    internal static RunQueueState Unknown { get; } = new(RunQueue.Idle, []);

    internal RunQueue Expected => Unsent.Aggregate(Confirmed, (queue, action) => queue.After(action));
}
