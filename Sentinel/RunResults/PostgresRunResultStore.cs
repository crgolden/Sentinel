namespace Sentinel.RunResults;

using System.Text.Json;
using Npgsql;
using Sentinel.Sessions;
using static Sentinel.PostgresCommands;

public sealed class PostgresRunResultStore(NpgsqlDataSource dataSource, TimeProvider timeProvider, StoreChanges changes) : IMachineRunResultStore, IOperatorRunResultStore
{
    public async Task ReportAsync(string machineId, IReadOnlyList<RunResult> results, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);
        Add(batch, SessionSql.TouchMachine, Text(machineId), Instant(timeProvider.GetUtcNow()));
        Add(batch, RunResultSql.Unlist, Text(machineId));
        foreach (var result in results)
        {
            Add(
                batch,
                RunResultSql.Upsert,
                Text(machineId),
                Text(result.Repository),
                Text(result.Checkout),
                Text(result.SessionId),
                Instant(result.StartedAt),
                Instant(result.CompletedAt),
                Text(Name(result.Verdict)),
                new NpgsqlParameter<bool> { TypedValue = result.Current },
                new NpgsqlParameter<string[]> { TypedValue = [.. result.OutdatedBy] },
                Json(JsonSerializer.Serialize(result.Steps, JsonSerializerOptions.Web)));
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        changes.Announce(StoreArea.RunResults, machineId);
    }

    public async Task<IReadOnlyList<ReportedRun>> LatestAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, RunResultSql.Latest, RunResultRows.ToReported, cancellationToken);
    }

    public async Task<IReadOnlyList<ReportedRun>> HistoryAsync(string repository, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, RunResultSql.History, RunResultRows.ToReported, cancellationToken, Text(repository));
    }
}
