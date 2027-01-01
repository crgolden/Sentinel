namespace Sentinel.Investigations;

using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using Sentinel.Sessions;
using static Sentinel.PostgresCommands;

public sealed class PostgresInvestigationStore(NpgsqlDataSource dataSource, TimeProvider timeProvider, StoreChanges changes) : IMachineInvestigationStore, IOperatorInvestigationStore
{
    public async Task ReportAsync(string machineId, IReadOnlyList<Investigation> investigations, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);
        Add(batch, SessionSql.TouchMachine, Text(machineId), Instant(timeProvider.GetUtcNow()));
        foreach (var investigation in investigations)
        {
            Add(
                batch,
                InvestigationSql.Upsert,
                Text(machineId),
                Text(investigation.Id),
                Text(investigation.Summary),
                Text(investigation.Status.ToString()),
                Text(investigation.Application),
                Text(investigation.Cause),
                Text(investigation.ClosedReason),
                Instant(investigation.OpenedAt),
                Instant(investigation.ChangedAt),
                Json(JsonSerializer.Serialize(investigation.Runs, JsonSerializerOptions.Web)),
                Draft(investigation.Draft));
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        changes.Announce(StoreArea.Investigations, machineId);
    }

    public async Task<IReadOnlyList<ReportedInvestigation>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, InvestigationSql.List, InvestigationRows.ToReported, cancellationToken);
    }

    public async Task<ReportedInvestigation?> FindAsync(string machineId, string id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var found = await ReadAsync(connection, InvestigationSql.Find, InvestigationRows.ToReported, cancellationToken, Text(machineId), Text(id));
        return found.SingleOrDefault();
    }

    private static NpgsqlParameter Draft(InvestigationDraft? draft) =>
        draft is null
            ? new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = DBNull.Value }
            : Json(JsonSerializer.Serialize(draft, JsonSerializerOptions.Web));
}
