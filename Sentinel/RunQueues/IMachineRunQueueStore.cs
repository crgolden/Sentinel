namespace Sentinel.RunQueues;

public interface IMachineRunQueueStore
{
    Task<RunQueue> FindAsync(string machineId, CancellationToken cancellationToken);

    Task<RunQueue> JoinAsync(string machineId, string sessionId, string repository, CancellationToken cancellationToken);

    Task<RunQueue> LeaveAsync(string machineId, string sessionId, CancellationToken cancellationToken);

    Task<RunQueue> ExpireAsync(string machineId, string sessionId, DateTimeOffset headSince, CancellationToken cancellationToken);

    Task<RunQueue> StartAsync(string machineId, ActiveRun run, CancellationToken cancellationToken);

    Task<RunQueue> HandOverAsync(string machineId, CancellationToken cancellationToken);
}
