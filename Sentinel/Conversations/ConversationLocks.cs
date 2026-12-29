namespace Sentinel.Conversations;

using System.Collections.Concurrent;

public sealed class ConversationLocks
{
    private const int TurnsAtOnce = 1;

    private readonly ConcurrentDictionary<ConversationKey, SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(ConversationKey key, CancellationToken cancellationToken)
    {
        var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(TurnsAtOnce, TurnsAtOnce));
        await semaphore.WaitAsync(cancellationToken);
        return new Releaser(semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }
}
