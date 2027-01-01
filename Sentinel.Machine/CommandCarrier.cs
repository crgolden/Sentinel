namespace Sentinel.Machine;

using System.Threading.Channels;
using Microsoft.Extensions.Hosting;

public sealed class CommandCarrier(ICommandApi api, ICommandProgram program) : BackgroundService
{
    internal const string Interrupted = "The machine service stopped while carrying this out, so it may or may not have happened.";

    private readonly Channel<bool> _signals = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    private OwedReport? _owed;

    private volatile string? _failure;

    internal string? Failure => _failure;

    internal void Signal() => _signals.Writer.TryWrite(true);

    internal async Task CarryOutAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ReportOwedAsync(cancellationToken);
            while (await api.TakeAsync(cancellationToken) is { } command)
            {
                _owed = new OwedReport(command.Id, await ReportOfAsync(command, cancellationToken));
                await ReportOwedAsync(cancellationToken);
            }

            _failure = null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _failure = ex.Message;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var _ in _signals.Reader.ReadAllAsync(stoppingToken))
        {
            await CarryOutAsync(stoppingToken);
        }
    }

    private async Task ReportOwedAsync(CancellationToken cancellationToken)
    {
        if (_owed is { } owed)
        {
            await api.ReportAsync(owed.CommandId, owed.Report, cancellationToken);
            _owed = null;
        }
    }

    private async Task<CommandReport> ReportOfAsync(TakenCommand command, CancellationToken cancellationToken)
    {
        if (command.Interrupted)
        {
            return new CommandReport(CommandOutcome.Failed, Interrupted);
        }

        try
        {
            return await program.RunAsync(command, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return new CommandReport(CommandOutcome.Failed, ex.Message);
        }
    }
}
