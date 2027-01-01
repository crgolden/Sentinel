namespace Sentinel.Machine;

public interface IRunQueueApi
{
    Task<RunQueue> SendAsync(RunQueueAction action, CancellationToken cancellationToken);
}
