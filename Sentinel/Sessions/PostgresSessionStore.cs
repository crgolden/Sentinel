namespace Sentinel.Sessions;

using System.Data;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Npgsql;
using static Sentinel.PostgresCommands;

public sealed class PostgresSessionStore(NpgsqlDataSource dataSource, TimeProvider timeProvider, SessionActivity activity, StoreChanges changes, OperatorSigner signer, IOptions<CommandExpiryOptions> expiry)
    : IMachineSessionStore, IOperatorSessionStore, ICommandExpiry
{
    public async Task CheckInAsync(string machineId, string? problems, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await ExecuteAsync(connection, CommandSql.CheckIn, cancellationToken, Text(machineId), Instant(timeProvider.GetUtcNow()), Text(problems));
        changes.Announce(StoreArea.Machines, machineId);
    }

    public async Task<SessionDetail?> FindAsync(string machineId, string sessionId, CancellationToken cancellationToken) =>
        await FindAsync(sessionId, cancellationToken) is { } session && string.Equals(session.Summary.MachineId, machineId, StringComparison.Ordinal) ? session : null;

    public async Task MoveAsync(string machineId, string sessionId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);
        Add(batch, SessionSql.TouchMachine, Text(machineId), Instant(timeProvider.GetUtcNow()));
        Add(batch, SessionSql.SendAgainAfterAMove, Text(sessionId), Text(machineId));
        Add(batch, SessionSql.Move, Text(sessionId), Text(machineId));
        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        changes.Announce(StoreArea.Sessions, sessionId);
    }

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
        Add(batch, SessionSql.UpsertSession, Text(sessionId), Text(machineId), Text(upload.Goal), Instant(upload.StartedAt), Instant(upload.LastSeenAt), Instant(upload.EndedAt), Instant(upload.GoalAskedAt));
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
            Add(batch, SessionSql.UpsertItem, Text(sessionId), Text(item.Id), Text(item.Repository), Text(item.Summary), Text(Name(item.State)), Text(item.QuestionId), Json(item.Detail.GetRawText()), Instant(item.UpdatedAt), Text(machineId));
        }

        foreach (var reply in upload.Replies)
        {
            Add(batch, SessionSql.ReplyToAsk, Text(sessionId), Id(reply.Id), Text(reply.Reply), Instant(reply.RepliedAt), Text(machineId));
        }

        foreach (var ask in upload.ChatAsks)
        {
            Add(batch, SessionSql.UpsertChatAsk, Text(sessionId), Id(ask.Id), Text(ask.Question), Instant(ask.AskedAt), Text(ask.Reply), Instant(ask.RepliedAt), Text(machineId));
        }

        foreach (var entry in upload.Log)
        {
            Add(batch, SessionSql.UpsertLogEntry, Text(sessionId), Text(entry.Id), Instant(entry.LoggedAt), Text(entry.Summary), Text(entry.Evidence), Text(machineId));
        }

        foreach (var message in upload.CommitMessages)
        {
            Add(batch, SessionSql.UpsertCommitMessage, Text(sessionId), Text(message.Id), Text(message.Repository), Text(message.Message), new NpgsqlParameter<bool> { TypedValue = message.Ready }, Json(message.Detail.GetRawText()), Instant(message.WrittenAt), Instant(message.LandedAt), Text(machineId));
        }

        foreach (var claim in upload.Claims)
        {
            Add(batch, BoardSql.UpsertClaim, Text(sessionId), Text(claim.Id), Text(claim.Repository), new NpgsqlParameter<string[]> { TypedValue = [.. claim.Paths] }, Instant(claim.ClaimedAt), Instant(claim.ReleasedAt), Text(machineId));
        }

        foreach (var report in upload.Reports)
        {
            Add(batch, BoardSql.UpsertReport, Text(sessionId), Text(report.Id), Text(report.Kind), Text(report.Title), Text(report.Summary), Instant(report.ProducedAt), Json(JsonSerializer.Serialize(report.Findings, JsonSerializerOptions.Web)), Text(machineId));
        }

        foreach (var permission in upload.Permissions)
        {
            Add(batch, PermissionSql.Upsert, Text(sessionId), Text(permission.Id), Text(permission.Tool), Text(permission.Detail), Instant(permission.RequestedAt), Instant(permission.ClosedAt), Text(machineId));
        }

        var ownRows = batch.BatchCommands.Count;
        foreach (var handoff in upload.Handoffs)
        {
            Add(batch, BoardSql.HandOver, Text(sessionId), Text(handoff.Id), Text(handoff.ToSessionId), Text(handoff.Summary), Text(handoff.Detail), Instant(handoff.HandedAt), Text(machineId));
        }

        foreach (var receipt in upload.Taken)
        {
            Add(batch, BoardSql.TakeHandoff, Text(sessionId), Text(receipt.FromSessionId), Text(receipt.Id), Text(receipt.Outcome), Instant(receipt.TakenAt), Text(machineId));
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (batch.BatchCommands.Cast<NpgsqlBatchCommand>().Skip(ownRows).Any(command => command.RecordsAffected > 0))
        {
            activity.Signal();
        }

        foreach (var id in upload.Handoffs.Select(handoff => handoff.ToSessionId).Concat(upload.Taken.Select(receipt => receipt.FromSessionId)).Append(sessionId).Distinct(StringComparer.Ordinal))
        {
            changes.Announce(StoreArea.Sessions, id);
        }

        if (upload.Reports.Count > 0)
        {
            changes.Announce(StoreArea.Reports, sessionId);
        }
    }

    public async Task ReportStatesAsync(string machineId, IReadOnlyList<SessionState> states, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);
        foreach (var state in states)
        {
            Add(batch, SessionSql.ReportState, Text(machineId), Text(state.SessionId), Instant(state.StoppedAt), Json(JsonSerializer.Serialize(state.Timeline, JsonSerializerOptions.Web)));
        }

        Add(batch, SessionSql.TouchMachine, Text(machineId), Instant(timeProvider.GetUtcNow()));
        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        foreach (var (state, command) in states.Zip(batch.BatchCommands.Cast<NpgsqlBatchCommand>()))
        {
            if (command.RecordsAffected > 0)
            {
                changes.Announce(StoreArea.Sessions, state.SessionId);
            }
        }
    }

    public async Task<bool> SaveReportContentAsync(string machineId, string sessionId, string reportId, string content, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(BoardSql.SaveReportContent);
        command.Parameters.AddRange(new[] { Text(machineId), Text(sessionId), Text(reportId), Text(content) });
        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            return false;
        }

        changes.Announce(StoreArea.Reports, sessionId);
        return true;
    }

    public Task LandAsync(string machineId, string sessionId, string commitMessageId, CancellationToken cancellationToken) =>
        ChangeAsync(sessionId, SessionSql.Land, cancellationToken, Text(machineId), Text(sessionId), Text(commitMessageId), Instant(timeProvider.GetUtcNow()));

    public async Task<OperatorChanges> ChangesAsync(string machineId, long after, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var revisions = await ReadAsync(connection, SessionSql.Revision, reader => reader.GetInt64(0), cancellationToken);
        var answered = await ReadAsync(connection, SessionSql.AnsweredSince, SessionRows.ToQuestion, cancellationToken, Text(machineId), Number(after));
        var asked = await ReadAsync(connection, SessionSql.AskedSince, SessionRows.ToAsk, cancellationToken, Text(machineId), Number(after));
        var committed = await ReadAsync(connection, SessionSql.CommittedSince, SessionRows.ToCommitted, cancellationToken, Text(machineId), Number(after));
        var marked = await ReadAsync(connection, SessionSql.MarkedSince, SessionRows.ToMarked, cancellationToken, Text(machineId), Number(after));
        var handoffs = await ReadAsync(connection, BoardSql.HandoffsSince, BoardRows.ToHandoff, cancellationToken, Text(machineId), Number(after));
        var decided = await ReadAsync(connection, PermissionSql.DecidedSince, PermissionRows.ToPermission, cancellationToken, Text(machineId), Number(after));
        return new OperatorChanges(revisions.Single(), answered, asked, committed) { Marked = marked, Handoffs = handoffs, Decided = decided };
    }

    public async Task<TakenCommand?> TakeCommandAsync(string machineId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var taken = await ReadAsync(connection, CommandSql.Take, CommandRows.ToTaken, cancellationToken, Text(machineId), Instant(timeProvider.GetUtcNow()), Instant(ExpiredBefore()));
        if (taken is not [var command])
        {
            return null;
        }

        changes.Announce(StoreArea.Sessions, command.SessionId);
        return command;
    }

    public async Task CompleteCommandAsync(string machineId, Guid commandId, CommandReport report, CancellationToken cancellationToken)
    {
        await EndCommandsAsync(CommandSql.Complete, cancellationToken, Text(machineId), Id(commandId), Instant(timeProvider.GetUtcNow()), Text(Name(report.Outcome)), Text(report.Detail));
    }

    public async Task ExpireCommandsAsync(CancellationToken cancellationToken) =>
        await EndCommandsAsync(CommandSql.Expire, cancellationToken, Instant(timeProvider.GetUtcNow()), Instant(ExpiredBefore()));

    public Task<bool> CancelCommandAsync(Guid operatorId, Guid commandId, CancellationToken cancellationToken) =>
        EndCommandsAsync(CommandSql.Cancel, cancellationToken, Id(commandId), Instant(timeProvider.GetUtcNow()), Id(operatorId));

    public async Task<IReadOnlyList<MachineStatus>> MachinesAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, CommandSql.Machines, SessionRows.ToMachine, cancellationToken);
    }

    public async Task<IReadOnlyList<SessionCommand>> CommandsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, CommandSql.Latest, CommandRows.ToCommand, cancellationToken, Text(null));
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
                await ReadAsync(connection, SessionSql.Asks, SessionRows.ToShownAsk, cancellationToken, Text(sessionId)),
                await ReadAsync(connection, SessionSql.LogEntries, SessionRows.ToLogEntry, cancellationToken, Text(sessionId)),
                await ReadAsync(connection, SessionSql.CommitMessages, SessionRows.ToCommitMessage, cancellationToken, Text(sessionId)))
            {
                Claims = await ReadAsync(connection, BoardSql.SessionClaims, BoardRows.ToClaim, cancellationToken, Text(sessionId)),
                Handoffs = await ReadAsync(connection, BoardSql.SessionHandoffs, BoardRows.ToHandoff, cancellationToken, Text(sessionId)),
                Reports = await ReadAsync(connection, BoardSql.SessionReports, BoardRows.ToReport, cancellationToken, Text(sessionId)),
                Permissions = await ReadAsync(connection, PermissionSql.OfSession, PermissionRows.ToPermission, cancellationToken, Text(sessionId)),
                Timeline = (await ReadAsync(connection, SessionSql.Timeline, SessionRows.ToTimeline, cancellationToken, Text(sessionId))).Single(),
                Commands = await ReadAsync(connection, CommandSql.Latest, CommandRows.ToCommand, cancellationToken, Text(sessionId)),
            }
            : null;
    }

    public Task<bool> AnswerAsync(Guid operatorId, SessionQuestion question, string answer, CancellationToken cancellationToken)
    {
        var at = StorableNow();
        var signature = signer.Answer(question, answer, at);
        return ChangeAsync(
            question.SessionId,
            SessionSql.Answer,
            cancellationToken,
            Text(question.SessionId),
            Text(question.Id),
            Text(answer),
            Instant(at),
            Id(operatorId),
            Text(signature.Signed),
            Text(signature.Value),
            Text(question.Question),
            Text(question.Context),
            Text(question.Recommendation),
            new NpgsqlParameter<string[]> { TypedValue = [.. question.Options] });
    }

    public Task<bool> DecideAsync(Guid operatorId, SessionPermission permission, PermissionDecision decision, CancellationToken cancellationToken)
    {
        var at = StorableNow();
        var signature = signer.Decision(permission, decision, at);
        return ChangeAsync(
            permission.SessionId,
            PermissionSql.Decide,
            cancellationToken,
            Text(permission.SessionId),
            Text(permission.Id),
            Text(Name(decision)),
            Instant(at),
            Id(operatorId),
            Text(signature.Signed),
            Text(signature.Value),
            Text(permission.Tool),
            Text(permission.Detail));
    }

    public Task AskAsync(Guid operatorId, string sessionId, string question, CancellationToken cancellationToken)
    {
        var at = StorableNow();
        var id = Guid.CreateVersion7();
        var signature = signer.Ask(sessionId, id, question, at);
        return ChangeAsync(sessionId, SessionSql.Ask, cancellationToken, Text(sessionId), Id(id), Text(question), Instant(at), Id(operatorId), Text(signature.Signed), Text(signature.Value));
    }

    public Task<bool> MarkCommittedAsync(Guid operatorId, string sessionId, string commitMessageId, string message, CancellationToken cancellationToken) =>
        ChangeAsync(sessionId, SessionSql.MarkCommitted, cancellationToken, Text(sessionId), Text(commitMessageId), Text(message), Instant(timeProvider.GetUtcNow()), Id(operatorId));

    public Task<bool> TakeBackMarkAsync(string sessionId, string commitMessageId, string message, CancellationToken cancellationToken) =>
        ChangeAsync(sessionId, SessionSql.TakeBackMark, cancellationToken, Text(sessionId), Text(commitMessageId), Text(message));

    public async Task MarkReadAsync(string sessionId, Guid askId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await ExecuteAsync(connection, SessionSql.MarkRead, cancellationToken, Text(sessionId), Id(askId), Instant(timeProvider.GetUtcNow()));
        changes.Announce(StoreArea.Sessions, sessionId);
    }

    public Task StartAsync(Guid operatorId, string machineId, string message, CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid().ToString();
        return ChangeAsync(sessionId, CommandSql.Start, cancellationToken, Id(Guid.CreateVersion7()), Text(machineId), Text(sessionId), Text(message), Instant(timeProvider.GetUtcNow()), Id(operatorId));
    }

    public Task<bool> ResumeAsync(Guid operatorId, string sessionId, string message, CancellationToken cancellationToken) =>
        DirectAsync(operatorId, sessionId, CommandAction.Resume, message, cancellationToken);

    public Task<bool> StopAsync(Guid operatorId, string sessionId, CancellationToken cancellationToken) =>
        DirectAsync(operatorId, sessionId, CommandAction.Stop, null, cancellationToken);

    private static NpgsqlParameter<Guid> Id(Guid value) => new() { TypedValue = value };

    private static NpgsqlParameter<long> Number(long value) => new() { TypedValue = value };

    private DateTimeOffset ExpiredBefore() => timeProvider.GetUtcNow() - TimeSpan.FromMinutes(expiry.Value.ExpireAfterMinutes);

    private DateTimeOffset StorableNow()
    {
        var now = timeProvider.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private Task<bool> DirectAsync(Guid operatorId, string sessionId, CommandAction action, string? message, CancellationToken cancellationToken) =>
        ChangeAsync(sessionId, CommandSql.Direct, cancellationToken, Id(Guid.CreateVersion7()), Text(sessionId), Text(Name(action)), Text(message), Instant(timeProvider.GetUtcNow()), Id(operatorId));

    private async Task<bool> EndCommandsAsync(string sql, CancellationToken cancellationToken, params NpgsqlParameter[] parameters)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var ended = await ReadAsync(connection, sql, SessionRows.ToSessionId, cancellationToken, parameters);
        foreach (var sessionId in ended)
        {
            changes.Announce(StoreArea.Sessions, sessionId);
        }

        return ended.Count > 0;
    }

    private async Task<bool> ChangeAsync(string sessionId, string sql, CancellationToken cancellationToken, params NpgsqlParameter[] parameters)
    {
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddRange(parameters);
        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            return false;
        }

        activity.Signal();
        changes.Announce(StoreArea.Sessions, sessionId);
        return true;
    }
}
