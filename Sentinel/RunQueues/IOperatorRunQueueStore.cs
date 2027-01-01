namespace Sentinel.RunQueues;

public interface IOperatorRunQueueStore
{
    Task<IReadOnlyList<RunQueue>> ListAsync(CancellationToken cancellationToken);

    Task MoveAsync(string machineId, string sessionId, QueueMove move, CancellationToken cancellationToken);

    Task RemoveAsync(string machineId, string sessionId, CancellationToken cancellationToken);
}
