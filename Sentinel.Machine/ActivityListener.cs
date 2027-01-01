namespace Sentinel.Machine;

using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

public sealed class ActivityListener(ISessionApi api, TimeProvider timeProvider, IOptions<SyncOptions> options) : BackgroundService
{
    internal const string Changed = "changed";

    private readonly Channel<bool> _arrivals = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    private readonly Channel<bool> _wakes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    private volatile bool _listening;

    internal bool Listening => _listening;

    internal string? Failure { get; private set; }

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        using var interval = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.IntervalSeconds), timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(interval.Token, cancellationToken);
        Task wake = _wakes.Reader.ReadAsync(either.Token).AsTask();
        await wake.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    internal bool TakeArrival() => _arrivals.Reader.TryRead(out _);

    internal void Wake() => _wakes.Writer.TryWrite(true);

    internal async Task ListenAsync(CancellationToken cancellationToken)
    {
        using var silence = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.SilenceSeconds), timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(silence.Token, cancellationToken);
        try
        {
            await foreach (var type in api.ActivityAsync(either.Token))
            {
                silence.CancelAfter(TimeSpan.FromSeconds(options.Value.SilenceSeconds));
                _listening = true;
                Failure = null;
                if (string.Equals(type, Changed, StringComparison.Ordinal))
                {
                    _arrivals.Writer.TryWrite(true);
                    Wake();
                }
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            Failure = ex.Message;
        }
        finally
        {
            _listening = false;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), timeProvider);
        do
        {
            await ListenAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
