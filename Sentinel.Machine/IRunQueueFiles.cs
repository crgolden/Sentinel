namespace Sentinel.Machine;

public interface IRunQueueFiles
{
    Task<RunQueueState> ReadStateAsync(CancellationToken cancellationToken);

    Task WriteStateAsync(RunQueueState state, CancellationToken cancellationToken);

    Task WriteTurnAsync(QueuedRun next, CancellationToken cancellationToken);
}
