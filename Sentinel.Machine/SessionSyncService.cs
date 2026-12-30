namespace Sentinel.Machine;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

public sealed class SessionSyncService(SessionSync sync, ISessionFiles files, TimeProvider timeProvider, IOptions<SyncOptions> options) : BackgroundService
{
    private const string RefusalSeparator = "; ";

    internal async Task SyncAsync(CancellationToken cancellationToken) =>
        await files.WriteStatusAsync(new SyncStatus(timeProvider.GetUtcNow(), await FailureAsync(cancellationToken)), cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), timeProvider);
        do
        {
            await SyncAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task<string?> FailureAsync(CancellationToken cancellationToken)
    {
        try
        {
            var state = await sync.RunOnceAsync(cancellationToken);
            return state.Refused.IsEmpty ? null : string.Join(RefusalSeparator, state.Refused.Select(refused => $"{refused.Key}: {refused.Value.Reason}"));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return ex.Message;
        }
    }
}
