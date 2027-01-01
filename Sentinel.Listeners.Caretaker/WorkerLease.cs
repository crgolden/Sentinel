namespace Sentinel.Listeners.Caretaker;

using System.Data;
using Npgsql;
using static Sentinel.PostgresCommands;

public sealed class WorkerLease(NpgsqlConnection connection) : IWorkerLease
{
    public Task VerifyAsync(CancellationToken cancellationToken) => ExecuteAsync(connection, EventSql.VerifyLead, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await using (connection)
        {
            if (connection.State is ConnectionState.Open)
            {
                await ExecuteAsync(connection, EventSql.StopLeading, CancellationToken.None);
            }
        }
    }
}
