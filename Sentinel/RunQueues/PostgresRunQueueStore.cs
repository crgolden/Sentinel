namespace Sentinel.RunQueues;

using System.Data;
using Npgsql;
using Sentinel.Sessions;
using static Sentinel.PostgresCommands;

public sealed class PostgresRunQueueStore(NpgsqlDataSource dataSource, TimeProvider timeProvider, SessionActivity activity, StoreChanges changes) : IMachineRunQueueStore, IOperatorRunQueueStore
{
    public async Task<RunQueue> FindAsync(string machineId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        return await ReadQueueAsync(connection, machineId, cancellationToken);
    }

    public async Task<IReadOnlyList<RunQueue>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        List<RunQueue> queues = [];
        foreach (var machineId in await ReadAsync(connection, RunQueueSql.MachineIds, SessionRows.ToSessionId, cancellationToken))
        {
            queues.Add(await ReadQueueAsync(connection, machineId, cancellationToken));
        }

        return queues;
    }

    public Task<RunQueue> JoinAsync(string machineId, string sessionId, string repository, CancellationToken cancellationToken) =>
        ChangeAsync(machineId, connection => ExecuteAsync(connection, RunQueueSql.Join, cancellationToken, Text(machineId), Text(sessionId), Text(repository), Instant(timeProvider.GetUtcNow())), Unmoved, cancellationToken);

    public Task<RunQueue> LeaveAsync(string machineId, string sessionId, CancellationToken cancellationToken) =>
        ChangeAsync(machineId, connection => ExecuteAsync(connection, RunQueueSql.Leave, cancellationToken, Text(machineId), Text(sessionId)), Unmoved, cancellationToken);

    public Task<RunQueue> ExpireAsync(string machineId, string sessionId, DateTimeOffset headSince, CancellationToken cancellationToken) =>
        ChangeAsync(machineId, connection => ExecuteAsync(connection, RunQueueSql.Expire, cancellationToken, Text(machineId), Text(sessionId), Instant(headSince)), Unmoved, cancellationToken);

    public Task<RunQueue> StartAsync(string machineId, ActiveRun run, CancellationToken cancellationToken) =>
        ChangeAsync(
            machineId,
            async connection =>
            {
                await ExecuteAsync(connection, RunQueueSql.Start, cancellationToken, Text(machineId), Text(run.SessionId), Text(run.Repository), Instant(run.StartedAt));
                await ExecuteAsync(connection, RunQueueSql.Leave, cancellationToken, Text(machineId), Text(run.SessionId));
            },
            Unmoved,
            cancellationToken);

    public Task<RunQueue> HandOverAsync(string machineId, CancellationToken cancellationToken) =>
        ChangeAsync(machineId, connection => ExecuteAsync(connection, RunQueueSql.Finish, cancellationToken, Text(machineId), Instant(timeProvider.GetUtcNow())), Unmoved, cancellationToken);

    public async Task MoveAsync(string machineId, string sessionId, QueueMove move, CancellationToken cancellationToken)
    {
        await ChangeAsync(machineId, _ => Task.CompletedTask, sessionIds => QueueOrder.After(sessionIds, sessionId, move), cancellationToken);
        activity.Signal();
    }

    public async Task RemoveAsync(string machineId, string sessionId, CancellationToken cancellationToken)
    {
        await LeaveAsync(machineId, sessionId, cancellationToken);
        activity.Signal();
    }

    private static IReadOnlyList<string> Unmoved(IReadOnlyList<string> sessionIds) => sessionIds;

    private static async Task<RunQueue> ReadQueueAsync(NpgsqlConnection connection, string machineId, CancellationToken cancellationToken)
    {
        var active = await ReadAsync(connection, RunQueueSql.Active, RunQueueRows.ToActive, cancellationToken, Text(machineId));
        var waiting = await ReadAsync(connection, RunQueueSql.Waiting, RunQueueRows.ToQueued, cancellationToken, Text(machineId));
        return new RunQueue(machineId, active.SingleOrDefault(), waiting);
    }

    private async Task<RunQueue> ChangeAsync(string machineId, Func<NpgsqlConnection, Task> edit, Func<IReadOnlyList<string>, IReadOnlyList<string>> arrange, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteAsync(connection, RunQueueSql.LockMachine, cancellationToken, Text(machineId), Instant(timeProvider.GetUtcNow()));
        await edit(connection);
        var waiting = await ReadAsync(connection, RunQueueSql.Waiting, RunQueueRows.ToQueued, cancellationToken, Text(machineId));
        string[] order = [.. arrange([.. waiting.Select(run => run.SessionId)])];
        await ExecuteAsync(connection, RunQueueSql.Arrange, cancellationToken, Text(machineId), new NpgsqlParameter<string[]> { TypedValue = order }, Instant(timeProvider.GetUtcNow()));
        var queue = await ReadQueueAsync(connection, machineId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        changes.Announce(StoreArea.RunQueue, machineId);
        return queue;
    }
}
