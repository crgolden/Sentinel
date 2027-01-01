namespace Sentinel.Listeners.Caretaker;

public interface IEventStore
{
    Task<long> AddAsync(NewEvent added, CancellationToken cancellationToken);

    Task<CaretakerEvent> FindAsync(long id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CaretakerEvent>> RecentAsync(CancellationToken cancellationToken);

    Task CancelAsync(long id, CancellationToken cancellationToken);

    Task<IWorkerLease?> TryLeadAsync(CancellationToken cancellationToken);

    Task RecoverAsync(CancellationToken cancellationToken);

    Task ScheduleAsync(IReadOnlyList<Schedule> schedules, CancellationToken cancellationToken);

    Task AdvanceAsync(CancellationToken cancellationToken);

    Task<CaretakerEvent?> ClaimAsync(CancellationToken cancellationToken);

    Task<CaretakerEvent?> ClaimOperatorsAsync(CancellationToken cancellationToken);

    Task FinishAsync(long id, RunOutcome outcome, CancellationToken cancellationToken);
}
