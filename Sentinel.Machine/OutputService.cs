namespace Sentinel.Machine;

using Microsoft.Extensions.Hosting;

public sealed class OutputService(IEnumerable<OutputReporter> reporters) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(reporters.Select(reporter => reporter.RunAsync(stoppingToken)));
}
