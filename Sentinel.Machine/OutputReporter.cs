namespace Sentinel.Machine;

public sealed class OutputReporter(IOutputSource source, IOutputApi api, TimeProvider timeProvider, OutputOptions options) : IProblemSource
{
    private string? _sent;

    private volatile string? _failure;

    public string? Failure => _failure;

    internal async Task ReportAsync(CancellationToken cancellationToken)
    {
        try
        {
            var output = await source.ReadAsync(cancellationToken);
            if (string.Equals(output, _sent, StringComparison.Ordinal))
            {
                _failure = null;
                return;
            }

            _failure = await api.SendAsync(output, cancellationToken);
            _sent = _failure is null ? output : null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _failure = ex.Message;
        }
    }

    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        if (options.Command.Count == 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.IntervalSeconds), timeProvider);
        do
        {
            await ReportAsync(cancellationToken);
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }
}
