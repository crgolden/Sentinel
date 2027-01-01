namespace Sentinel.Listeners.Caretaker;

using Microsoft.Extensions.Options;

public sealed class CompanionService(CaretakerTelemetry telemetry, TimeProvider timeProvider, IOptions<CaretakerOptions> caretaker, IOptions<RunOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (options.Value.Companion.Count > 0 && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                await KeepAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                telemetry.CompanionEnded(ex);
            }

            await Task.Delay(caretaker.Value.RetryDelay, timeProvider, stoppingToken);
        }
    }

    private async Task KeepAsync(CancellationToken cancellationToken)
    {
        using var companion = AgentProcess.Start(options.Value.Companion, options.Value);
        try
        {
            companion.Input.Close();
            var output = companion.Output.BaseStream.CopyToAsync(Stream.Null, cancellationToken);
            var error = companion.Error.ReadToEndAsync(cancellationToken);
            var exitCode = await companion.ExitAsync(cancellationToken);
            await output;
            throw new InvalidOperationException($"'{options.Value.Companion[0]}' ended with {exitCode}: {await error}");
        }
        catch (OperationCanceledException)
        {
            await companion.EndAsync();
            throw;
        }
    }
}
