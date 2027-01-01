namespace Sentinel.RunQueues;

public sealed record RunQueue(string MachineId, ActiveRun? Active, IReadOnlyList<QueuedRun> Waiting);
