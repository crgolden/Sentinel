using Npgsql;
using Sentinel.Migrations;

const string connectionVariable = "SENTINEL_MIGRATIONS_DATABASE";

var connectionString = Environment.GetEnvironmentVariable(connectionVariable);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException($"{connectionVariable} must hold the connection string of the database's owner.");
}

await using var dataSource = NpgsqlDataSource.Create(connectionString);
await MigrationRunner.ApplyAsync(dataSource, CancellationToken.None);
