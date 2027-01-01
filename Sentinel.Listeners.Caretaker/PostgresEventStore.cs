namespace Sentinel.Listeners.Caretaker;

using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using static Sentinel.PostgresCommands;

public sealed class PostgresEventStore(NpgsqlDataSource dataSource, TimeProvider timeProvider, IOptions<CaretakerOptions> options) : IEventStore
{
    internal const string StoppedDuringTheRun = "The service stopped during the run.";

    private const char Unstorable = '\0';

    private const char Replacement = '\uFFFD';

    public async Task<long> AddAsync(NewEvent added, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var ids = await ReadAsync(
            connection,
            EventSql.Add,
            reader => reader.GetInt64(0),
            cancellationToken,
            Text(Storable(added.Source)),
            Text(Storable(added.SourceId)),
            Text(Storable(added.Body)),
            Text(Storable(added.ConversationId)),
            new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Uuid, Value = added.RequestedBy is { } requestedBy ? requestedBy : DBNull.Value },
            Instant(timeProvider.GetUtcNow()));
        return ids.Single();
    }

    public async Task<CaretakerEvent> FindAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return (await ReadAsync(connection, EventSql.Find, EventRows.ToEvent, cancellationToken, Id(id))).Single();
    }

    public async Task<IReadOnlyList<CaretakerEvent>> RecentAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, EventSql.Recent, EventRows.ToEvent, cancellationToken, Instant(timeProvider.GetUtcNow() - options.Value.History));
    }

    public async Task CancelAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await ExecuteAsync(connection, EventSql.Cancel, cancellationToken, Id(id), Instant(timeProvider.GetUtcNow()));
    }

    public async Task<IWorkerLease?> TryLeadAsync(CancellationToken cancellationToken)
    {
        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        try
        {
            if ((await ReadAsync(connection, EventSql.TryLead, reader => reader.GetBoolean(0), cancellationToken)).Single())
            {
                return new WorkerLease(connection);
            }
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        await connection.DisposeAsync();
        return null;
    }

    public async Task RecoverAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await ExecuteAsync(connection, EventSql.Recover, cancellationToken, Attempts(), Instant(timeProvider.GetUtcNow()), Text(StoppedDuringTheRun));
    }

    public async Task ScheduleAsync(IReadOnlyList<Schedule> schedules, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var schedule in schedules)
        {
            await ExecuteAsync(
                connection,
                EventSql.Schedule,
                cancellationToken,
                Text(schedule.Name),
                Text(schedule.Body),
                Span(schedule.Every),
                new NpgsqlParameter<TimeOnly> { TypedValue = schedule.At },
                Instant(schedule.FirstDue(timeProvider.GetUtcNow())));
        }

        string[] names = [.. schedules.Select(schedule => schedule.Name)];
        await ExecuteAsync(connection, EventSql.Unschedule, cancellationToken, new NpgsqlParameter<string[]> { TypedValue = names });
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task AdvanceAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await ExecuteAsync(connection, EventSql.Fire, cancellationToken, Instant(timeProvider.GetUtcNow()), Text(EventSource.Timer), Text(EventSource.FollowUp), Text(Schedule.TimeSeparator));
        await ExecuteAsync(connection, EventSql.WakeAnswered, cancellationToken);
    }

    public Task<CaretakerEvent?> ClaimAsync(CancellationToken cancellationToken) => ClaimAsync(false, cancellationToken);

    public Task<CaretakerEvent?> ClaimOperatorsAsync(CancellationToken cancellationToken) => ClaimAsync(true, cancellationToken);

    public async Task FinishAsync(long id, RunOutcome outcome, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await (outcome.Kind switch
        {
            RunOutcomeKind.Completed => ExecuteAsync(connection, EventSql.Complete, cancellationToken, Id(id), Text(Storable(outcome.Reply)), Instant(now)),
            RunOutcomeKind.Waiting => ExecuteAsync(connection, EventSql.Wait, cancellationToken, Id(id), Text(outcome.Question), Instant(now + options.Value.AnswerDelay)),
            RunOutcomeKind.Failed => ExecuteAsync(connection, EventSql.Retry, cancellationToken, Id(id), Text(Storable(outcome.Failure)), Instant(now), Attempts(), Span(options.Value.RetryDelay)),
            RunOutcomeKind.Postponed => ExecuteAsync(connection, EventSql.Postpone, cancellationToken, Id(id), Text(Storable(outcome.Failure)), Instant(outcome.RetryAt ?? (now + options.Value.RetryDelay))),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Kind, null),
        });
        foreach (var followUp in outcome.FollowUps)
        {
            await ExecuteAsync(connection, EventSql.FollowUp, cancellationToken, Text(Storable(followUp.Name)), Text(Storable(followUp.Body)), Instant(followUp.DueAt));
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static string? Storable(string? text) => text?.Replace(Unstorable, Replacement);

    private static NpgsqlParameter<long> Id(long id) => new() { TypedValue = id };

    private static NpgsqlParameter<TimeSpan> Span(TimeSpan span) => new() { TypedValue = span, NpgsqlDbType = NpgsqlDbType.Interval };

    private async Task<CaretakerEvent?> ClaimAsync(bool operatorsOnly, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteAsync(connection, EventSql.LockClaims, cancellationToken);
        var claimed = await ReadAsync(
            connection,
            EventSql.Claim,
            EventRows.ToEvent,
            cancellationToken,
            Instant(timeProvider.GetUtcNow()),
            Text(EventSource.Operator),
            new NpgsqlParameter<bool> { TypedValue = operatorsOnly });
        await transaction.CommitAsync(cancellationToken);
        return claimed.SingleOrDefault();
    }

    private NpgsqlParameter<int> Attempts() => new() { TypedValue = options.Value.MaxAttempts };
}
