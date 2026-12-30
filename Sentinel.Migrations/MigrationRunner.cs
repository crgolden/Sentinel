namespace Sentinel.Migrations;

using Npgsql;

public static class MigrationRunner
{
    private const string FileExtension = ".sql";

    private const long AdvisoryLockKey = 5_310_001;

    private const string LockSql = "SELECT pg_advisory_lock($1)";

    private const string CreateHistorySql = """
        CREATE TABLE IF NOT EXISTS schema_migrations (
            filename TEXT PRIMARY KEY,
            applied_at TIMESTAMPTZ NOT NULL DEFAULT now()
        )
        """;

    private const string AppliedSql = "SELECT filename FROM schema_migrations";

    private const string RecordSql = "INSERT INTO schema_migrations (filename) VALUES ($1)";

    public static async Task<IReadOnlyList<string>> ApplyAsync(NpgsqlDataSource dataSource, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await ExecuteAsync(connection, LockSql, cancellationToken, new NpgsqlParameter<long> { TypedValue = AdvisoryLockKey });
        await ExecuteAsync(connection, CreateHistorySql, cancellationToken);
        var applied = await AppliedAsync(connection, cancellationToken);
        List<string> added = [];
        foreach (var filename in Filenames().Where(filename => !applied.Contains(filename)))
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await ExecuteAsync(connection, await ReadAsync(filename, cancellationToken), cancellationToken);
            await ExecuteAsync(connection, RecordSql, cancellationToken, new NpgsqlParameter<string> { TypedValue = filename });
            await transaction.CommitAsync(cancellationToken);
            added.Add(filename);
        }

        return added;
    }

    private static IEnumerable<string> Filenames() =>
        typeof(MigrationRunner).Assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(FileExtension, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

    private static async Task<string> ReadAsync(string filename, CancellationToken cancellationToken)
    {
        await using var stream = typeof(MigrationRunner).Assembly.GetManifestResourceStream(filename)
            ?? throw new InvalidOperationException($"The migration '{filename}' is not embedded.");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static async Task<HashSet<string>> AppliedAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        HashSet<string> applied = new(StringComparer.Ordinal);
        await using var command = new NpgsqlCommand(AppliedSql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            applied.Add(reader.GetString(0));
        }

        return applied;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken, params NpgsqlParameter[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
