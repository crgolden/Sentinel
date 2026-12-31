namespace Sentinel.Sessions;

using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

public sealed class SessionActivity(TimeProvider timeProvider, IOptions<SessionActivityOptions> options)
{
    internal const string Changed = "changed";

    internal const string Idle = "idle";

    private readonly ConcurrentDictionary<Guid, Channel<bool>> _listeners = new();

    internal void Signal()
    {
        foreach (var listener in _listeners.Values)
        {
            listener.Writer.TryWrite(true);
        }
    }

    internal async IAsyncEnumerable<SseItem<DateTimeOffset>> ListenAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var id = Guid.CreateVersion7();
        var signals = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        _listeners[id] = signals;
        try
        {
            yield return Event(Changed);
            var type = await NextAsync(signals.Reader, cancellationToken);
            while (!cancellationToken.IsCancellationRequested)
            {
                yield return Event(type);
                type = await NextAsync(signals.Reader, cancellationToken);
            }
        }
        finally
        {
            _listeners.TryRemove(id, out _);
        }
    }

    private SseItem<DateTimeOffset> Event(string type) => new(timeProvider.GetUtcNow(), type);

    private async Task<string> NextAsync(ChannelReader<bool> signals, CancellationToken cancellationToken)
    {
        using var heartbeat = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.HeartbeatSeconds), timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(heartbeat.Token, cancellationToken);
        try
        {
            await signals.ReadAsync(either.Token);
            return Changed;
        }
        catch (OperationCanceledException)
        {
            return Idle;
        }
    }
}
