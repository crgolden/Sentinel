namespace Sentinel.Listeners.Caretaker;

public interface IWorkerLease : IAsyncDisposable
{
    Task VerifyAsync(CancellationToken cancellationToken);
}
