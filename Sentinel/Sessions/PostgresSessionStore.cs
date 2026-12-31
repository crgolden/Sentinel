namespace Sentinel.Sessions;

using System.Data;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

public sealed class PostgresSessionStore(NpgsqlDataSource dataSource, TimeProvider timeProvider, SessionActivity activity) : IMachineSessionStore, IOperatorSessionStore
{
    public async Task<IReadOnlyList<string>> SessionIdsAsync(string machineId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, SessionSql.MachineSessionIds, SessionRows.ToSessionId, cancellationToken, Text(machineId));
    }

    public async Task UploadAsync(string machineId, string sessionId, SessionUpload upload, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);
        Add(batch, SessionSql.TouchMachine, Text(machineId), Instant(timeProvider.GetUtcNow()));
        Add(batch, SessionSql.SendAgainAfterAMove, Text(sessionId), Text(machineId));
        Add(batch, SessionSql.UpsertSession, Text(sessionId), Text(machineId), Text(upload.Goal), Instant(upload.StartedAt), Instant(upload.LastSeenAt), Instant(upload.EndedAt));
        foreach (var question in upload.Questions)
        {
            Add(
                batch,
                SessionSql.UpsertQuestion,
                Text(sessionId),
                Text(question.Id),
                Text(question.Question),
                Text(question.Context),
                Text(question.Recommendation),
                new NpgsqlParameter<string[]> { TypedValue = [.. question.Options] },
                Text(question.Authority),
                Instant(question.AskedAt),
                Instant(question.WithdrawnAt),
                Text(question.WithdrawnReason),
                Text(machineId));
        }

        foreach (var item in upload.Items)
        {
            Add(batch, SessionSql.UpsertItem, Text(sessionId), Text(item.Id), Text(item.Repository), Text(item.Summary), Text(StateText(item.State)), Text(item.QuestionId), Json(item.Detail), Instant(item.UpdatedAt), Text(machineId));
        }

        foreach (var reply in upload.Replies)
        {
            Add(batch, SessionSql.ReplyToAsk, Text(sessionId), Id(reply.Id), Text(reply.Reply), Instant(reply.RepliedAt), Text(machineId));
        }

        foreach (var entry in upload.Log)
        {
            Add(batch, SessionSql.UpsertLogEntry, Text(sessionId), Text(entry.Id), Instant(entry.LoggedAt), Text(entry.Summary), Text(entry.Evidence), Text(machineId));
        }

        foreach (var message in upload.CommitMessages)
        {
            Add(batch, SessionSql.UpsertCommitMessage, Text(sessionId), Text(message.Id), Text(message.Repository), Text(message.Message), new NpgsqlParameter<bool> { TypedValue = message.Ready }, Json(message.Detail), Instant(message.WrittenAt), Instant(message.LandedAt), Text(machineId));
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task LandAsync(string machineId, string sessionId, string commitMessageId, CancellationToken cancellationToken) =>
        ChangeAsync(SessionSql.Land, cancellationToken, Text(machineId), Text(sessionId), Text(commitMessageId), Instant(timeProvider.GetUtcNow()));

    public async Task<OperatorChanges> ChangesAsync(string machineId, long after, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var revisions = await ReadAsync(connection, SessionSql.Revision, reader => reader.GetInt64(0), cancellationToken);
        var answered = await ReadAsync(connection, SessionSql.AnsweredSince, SessionRows.ToQuestion, cancellationToken, Text(machineId), Number(after));
        var asked = await ReadAsync(connection, SessionSql.AskedSince, SessionRows.ToAsk, cancellationToken, Text(machineId), Number(after));
        var committed = await ReadAsync(connection, SessionSql.CommittedSince, SessionRows.ToCommitted, cancellationToken, Text(machineId), Number(after));
        return new OperatorChanges(revisions.Single(), answered, asked, committed);
    }

    public async Task<IReadOnlyList<SessionSummary>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, SessionSql.Summaries, SessionRows.ToSummary, cancellationToken, Text(null));
    }

    public async Task<SessionDetail?> FindAsync(string sessionId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var summaries = await ReadAsync(connection, SessionSql.Summaries, SessionRows.ToSummary, cancellationToken, Text(sessionId));
        return summaries is [var summary]
            ? new SessionDetail(
                summary,
                await ReadAsync(connection, SessionSql.Questions, SessionRows.ToQuestion, cancellationToken, Text(sessionId)),
                await ReadAsync(connection, SessionSql.Items, SessionRows.ToItem, cancellationToken, Text(sessionId)),
                await ReadAsync(connection, SessionSql.Asks, SessionRows.ToAsk, cancellationToken, Text(sessionId)),
                await ReadAsync(connection, SessionSql.LogEntries, SessionRows.ToLogEntry, cancellationToken, Text(sessionId)),
                await ReadAsync(connection, SessionSql.CommitMessages, SessionRows.ToCommitMessage, cancellationToken, Text(sessionId)))
            : null;
    }

    public Task<bool> AnswerAsync(Guid operatorId, string sessionId, string questionId, string answer, CancellationToken cancellationToken) =>
        ChangeAsync(SessionSql.Answer, cancellationToken, Text(sessionId), Text(questionId), Text(answer), Instant(timeProvider.GetUtcNow()), Id(operatorId));

    public Task AskAsync(Guid operatorId, string sessionId, string question, CancellationToken cancellationToken) =>
        ChangeAsync(SessionSql.Ask, cancellationToken, Text(sessionId), Id(Guid.CreateVersion7()), Text(question), Instant(timeProvider.GetUtcNow()), Id(operatorId));

    private static void Add(NpgsqlBatch batch, string sql, params NpgsqlParameter[] parameters)
    {
        var command = new NpgsqlBatchCommand(sql);
        command.Parameters.AddRange(parameters);
        batch.BatchCommands.Add(command);
    }

    private static async Task<IReadOnlyList<T>> ReadAsync<T>(NpgsqlConnection connection, string sql, Func<NpgsqlDataReader, T> map, CancellationToken cancellationToken, params NpgsqlParameter[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        List<T> rows = [];
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(map(reader));
        }

        return rows;
    }

    private static NpgsqlParameter Text(string? value) => new() { NpgsqlDbType = NpgsqlDbType.Text, Value = value is null ? DBNull.Value : value };

    private static NpgsqlParameter Instant(DateTimeOffset? value) => new() { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = value is { } instant ? instant.ToUniversalTime() : DBNull.Value };

    private static NpgsqlParameter Json(JsonElement value) => new() { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = value.GetRawText() };

    private static NpgsqlParameter<Guid> Id(Guid value) => new() { TypedValue = value };

    private static NpgsqlParameter<long> Number(long value) => new() { TypedValue = value };

    private static string StateText(ItemState state) => JsonNamingPolicy.KebabCaseLower.ConvertName(state.ToString());

    private async Task<bool> ChangeAsync(string sql, CancellationToken cancellationToken, params NpgsqlParameter[] parameters)
    {
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddRange(parameters);
        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            return false;
        }

        activity.Signal();
        return true;
    }
}
