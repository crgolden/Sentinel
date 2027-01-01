namespace Sentinel.Listeners.Caretaker;

using Microsoft.Extensions.Options;

public sealed class EventWorker(
    IEventStore store,
    IAgentRuns runs,
    RunningEvents running,
    WorkerPulse pulse,
    CaretakerTelemetry telemetry,
    TimeProvider timeProvider,
    IOptions<CaretakerOptions> options,
    IReadOnlyList<Schedule> schedules) : BackgroundService
{
    internal async Task LeadAsync(CancellationToken cancellationToken)
    {
        await using var lease = await store.TryLeadAsync(cancellationToken);
        if (lease is null)
        {
            return;
        }

        await store.RecoverAsync(cancellationToken);
        await store.ScheduleAsync(schedules, cancellationToken);
        using var lead = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var leading = lead.Token;
        List<Task> tasks =
        [
            KeepAsync(lease, leading),
            .. Enumerable.Range(0, options.Value.Lanes).Select(_ => WorkAsync(store.ClaimAsync, leading)),
            .. Enumerable.Range(0, options.Value.OperatorLanes).Select(_ => WorkAsync(store.ClaimOperatorsAsync, leading)),
        ];
        await Task.WhenAny(tasks);
        await lead.CancelAsync();
        await Task.WhenAll(tasks);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await LeadAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                telemetry.WorkerFailed(ex);
            }

            await PauseAsync(stoppingToken);
        }
    }

    private async Task KeepAsync(IWorkerLease lease, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await lease.VerifyAsync(cancellationToken);
            await store.AdvanceAsync(cancellationToken);
            pulse.Beat();
            await PauseAsync(cancellationToken);
        }
    }

    private async Task WorkAsync(Func<CancellationToken, Task<CaretakerEvent?>> claimAsync, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (await claimAsync(cancellationToken) is { } claimed)
            {
                await WorkAsync(claimed, cancellationToken);
            }
            else
            {
                await PauseAsync(cancellationToken);
            }
        }
    }

    private async Task WorkAsync(CaretakerEvent claimed, CancellationToken cancellationToken)
    {
        using var activity = telemetry.StartRun(claimed);
        RunOutcome? outcome;
        try
        {
            var request = new RunRequest(claimed.Id, claimed.SessionId, claimed.Source, claimed.Body, claimed.Attempts, claimed.QuestionId, claimed.Failure)
            {
                Schedule = Schedule.NameOf(claimed),
                ReceivedAt = claimed.ReceivedAt,
            };
            outcome = await running.RunAsync(claimed.Id, token => RunUnlessCancelledAsync(request, token), cancellationToken);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            activity?.AddException(ex);
            outcome = new RunOutcome { Kind = RunOutcomeKind.Postponed, Failure = PostgresEventStore.StoppedDuringTheRun, RetryAt = timeProvider.GetUtcNow() };
        }
        catch (Exception ex)
        {
            activity?.AddException(ex);
            outcome = RunOutcome.Failed(ex.Message);
        }

        telemetry.RunEnded(activity, claimed, outcome);
        if (outcome is not null)
        {
            await store.FinishAsync(claimed.Id, outcome, CancellationToken.None);
        }
    }

    private async Task<RunOutcome?> RunUnlessCancelledAsync(RunRequest request, CancellationToken cancellationToken)
    {
        var current = await store.FindAsync(request.EventId, cancellationToken);
        return current.State == EventState.Cancelled ? null : await runs.RunAsync(request, cancellationToken);
    }

    private Task PauseAsync(CancellationToken cancellationToken) => Task.Delay(options.Value.Poll, timeProvider, cancellationToken);
}
