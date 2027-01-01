namespace Sentinel.Sessions;

using Microsoft.Extensions.Options;

public sealed class CommandExpiryService(ICommandExpiry commands, TimeProvider timeProvider, IOptions<CommandExpiryOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var expired = commands.ExpireCommandsAsync(stoppingToken);
            await expired.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }
}
