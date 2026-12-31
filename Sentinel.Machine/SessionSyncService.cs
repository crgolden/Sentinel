namespace Sentinel.Machine;

using Microsoft.Extensions.Hosting;

public sealed class SessionSyncService(SessionSync sync, ActivityListener listener, ISessionFiles files, TimeProvider timeProvider) : BackgroundService
{
    private const string RefusalSeparator = "; ";

    private bool _fetchOwed = true;

    internal async Task SyncAsync(CancellationToken cancellationToken)
    {
        var arrived = listener.TakeArrival();
        _fetchOwed |= arrived || !listener.Listening;
        var failure = await FailureAsync(cancellationToken);
        var written = files.WriteStatusAsync(new SyncStatus(timeProvider.GetUtcNow(), failure, listener.Listening, listener.Failure), cancellationToken);
        await written.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await SyncAsync(stoppingToken);
            await listener.WaitAsync(stoppingToken);
        }
    }

    private async Task<string?> FailureAsync(CancellationToken cancellationToken)
    {
        try
        {
            var state = await sync.RunOnceAsync(_fetchOwed, cancellationToken);
            _fetchOwed = false;
            return state.Refused.IsEmpty ? null : string.Join(RefusalSeparator, state.Refused.Select(refused => $"{refused.Key}: {refused.Value.Reason}"));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return ex.Message;
        }
    }
}
