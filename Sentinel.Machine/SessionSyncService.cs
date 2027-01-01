namespace Sentinel.Machine;

using Microsoft.Extensions.Hosting;

public sealed class SessionSyncService(SessionSync sync, RunQueueCarrier runQueue, CommandCarrier commands, IEnumerable<IProblemSource> sources, ActivityListener listener, StatusReporter status) : BackgroundService
{
    private const string ProblemSeparator = "; ";

    private bool _fetchOwed = true;

    internal async Task SyncAsync(CancellationToken cancellationToken)
    {
        var changed = listener.TakeArrival() || !listener.Listening;
        _fetchOwed |= changed;
        if (changed || commands.Failure is not null)
        {
            commands.Signal();
        }

        var (failure, refusals) = await SyncSessionsAsync(cancellationToken);
        var problems = Joined(
        [
            refusals,
            changed || runQueue.Behind ? await RefreshQueueAsync(cancellationToken) : null,
            commands.Failure,
            .. sources.Select(source => source.Failure),
        ]);
        await status.ReportAsync(failure, problems, listener, cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await SyncAsync(stoppingToken);
            await listener.WaitAsync(stoppingToken);
        }
    }

    private static string? Joined(IReadOnlyList<string?> found) =>
        found.All(string.IsNullOrWhiteSpace) ? null : string.Join(ProblemSeparator, found.OfType<string>().Distinct(StringComparer.Ordinal));

    private async Task<string?> RefreshQueueAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await runQueue.RefreshAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return ex.Message;
        }
    }

    private async Task<(string? Failure, string? Refusals)> SyncSessionsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var state = await sync.RunOnceAsync(_fetchOwed, cancellationToken);
            _fetchOwed = false;
            return (null, Joined(
            [
                .. state.Refused.Select(refused => $"{refused.Key}: {refused.Value.Reason}"),
                .. state.Reports.Where(sent => sent.Value.Refusal is not null).Select(sent => $"{sent.Key}: {sent.Value.Refusal}"),
            ]));
        }
        catch (AggregateException ex)
        {
            return (null, ex.Message);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return (ex.Message, null);
        }
    }
}
