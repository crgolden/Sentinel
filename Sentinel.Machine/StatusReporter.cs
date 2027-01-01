namespace Sentinel.Machine;

using Microsoft.Extensions.Options;

public sealed class StatusReporter(ISessionFiles files, ISessionApi api, TimeProvider timeProvider, IOptions<SyncOptions> options)
{
    private DateTimeOffset? _toldAt;

    private string? _told;

    internal async Task ReportAsync(string? failure, string? problems, ActivityListener listener, CancellationToken cancellationToken)
    {
        var unheard = await CheckInAsync(failure ?? problems, cancellationToken);
        var written = files.WriteStatusAsync(new SyncStatus(timeProvider.GetUtcNow(), failure ?? unheard, problems, listener.Listening, listener.Failure), cancellationToken);
        await written.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task<string?> CheckInAsync(string? problems, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (now - _toldAt < TimeSpan.FromSeconds(options.Value.CheckInSeconds) && string.Equals(problems, _told, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            await api.CheckInAsync(new MachineReport(problems), cancellationToken);
            (_toldAt, _told) = (now, problems);
            return null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return ex.Message;
        }
    }
}
