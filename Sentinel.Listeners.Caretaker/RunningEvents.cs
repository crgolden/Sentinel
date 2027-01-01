namespace Sentinel.Listeners.Caretaker;

public sealed class RunningEvents
{
    private readonly Lock _lock = new();
    private readonly Dictionary<long, CancellationTokenSource> _running = [];

    internal async Task<RunOutcome?> RunAsync(long id, Func<CancellationToken, Task<RunOutcome?>> run, CancellationToken cancellationToken)
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_lock)
        {
            _running[id] = source;
        }

        try
        {
            return await run(source.Token);
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            lock (_lock)
            {
                _running.Remove(id);
            }
        }
    }

    internal void Cancel(long id)
    {
        lock (_lock)
        {
            if (_running.TryGetValue(id, out var source))
            {
                source.Cancel();
            }
        }
    }
}
