namespace Sentinel.Machine;

using System.Net;
using System.Security.Cryptography;

public sealed class SessionSync(ISessionFiles files, ISessionApi api, ICommitHistory history)
{
    public async Task<SyncState> RunOnceAsync(bool fetch, CancellationToken cancellationToken)
    {
        var state = await files.ReadStateAsync(cancellationToken);
        await RestoreLostAsync(state, cancellationToken);
        await RestoreRequestedAsync(cancellationToken);
        var sessionIds = files.SessionIds().ToHashSet(StringComparer.Ordinal);
        List<Exception> failures = [];
        foreach (var sessionId in sessionIds)
        {
            try
            {
                state = await UploadAsync(state, sessionId, cancellationToken);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.InternalServerError)
            {
                failures.Add(new InvalidOperationException($"{sessionId}: {ex.Message}", ex));
            }
        }

        foreach (var sessionId in state.Sent.Keys.Union(state.Refused.Keys, StringComparer.Ordinal).Except(sessionIds, StringComparer.Ordinal))
        {
            state = await RestoreMissingAsync(state, sessionId, cancellationToken);
        }

        var landed = await LandAsync(state.Sent.Keys.Intersect(sessionIds, StringComparer.Ordinal).Except(state.Refused.Keys, StringComparer.Ordinal), cancellationToken);
        if (fetch || landed)
        {
            state = await FetchAsync(state, cancellationToken);
        }

        return failures.Count == 0 ? state : throw new AggregateException(failures);
    }

    private async Task RestoreLostAsync(SyncState state, CancellationToken cancellationToken)
    {
        if (!state.IsNew())
        {
            return;
        }

        foreach (var sessionId in (await api.SessionIdsAsync(cancellationToken)).Where(SessionFiles.CanHold).Except(files.SessionIds(), StringComparer.Ordinal))
        {
            await RestoreAsync(sessionId, cancellationToken);
        }
    }

    private async Task RestoreRequestedAsync(CancellationToken cancellationToken)
    {
        foreach (var sessionId in files.RestoreRequests())
        {
            if (!files.SessionIds().Contains(sessionId, StringComparer.Ordinal))
            {
                await RestoreAsync(sessionId, cancellationToken);
            }

            files.CloseRestoreRequest(sessionId);
        }
    }

    private async Task<SyncState> UploadAsync(SyncState state, string sessionId, CancellationToken cancellationToken)
    {
        var content = await files.ReadRecordAsync(sessionId, cancellationToken);
        var digest = Convert.ToHexString(SHA256.HashData(content));
        if (state.Knows(sessionId, digest))
        {
            return state;
        }

        if (await api.UploadAsync(sessionId, content, cancellationToken) is { } reason)
        {
            return await SaveAsync(state.WithRefused(sessionId, new RefusedUpload(digest, reason)), cancellationToken);
        }

        if (!state.Sent.ContainsKey(sessionId) && await api.FindAsync(sessionId, cancellationToken) is { } stored)
        {
            await MergeAsync(sessionId, stored.Answered, stored.Asked, [], cancellationToken);
        }

        return await SaveAsync(state.WithSent(sessionId, digest), cancellationToken);
    }

    private async Task<SyncState> RestoreMissingAsync(SyncState state, string sessionId, CancellationToken cancellationToken) =>
        await RestoreAsync(sessionId, cancellationToken) ? state : await SaveAsync(state.Without(sessionId), cancellationToken);

    private async Task<bool> RestoreAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (await api.FindAsync(sessionId, cancellationToken) is not { } stored)
        {
            return false;
        }

        await MergeAsync(sessionId, stored.Answered, stored.Asked, [], cancellationToken);
        await files.RestoreRecordAsync(sessionId, stored.Record, cancellationToken);
        return true;
    }

    private async Task<bool> LandAsync(IEnumerable<string> sessionIds, CancellationToken cancellationToken)
    {
        var landed = false;
        foreach (var sessionId in sessionIds)
        {
            foreach (var commit in await WaitingAsync(sessionId, cancellationToken))
            {
                if (commit.Checkout() is { } checkout && await history.OnOriginAsync(checkout, commit.Message, commit.WrittenAt, cancellationToken))
                {
                    await api.LandAsync(sessionId, commit.Id, cancellationToken);
                    landed = true;
                }
            }
        }

        return landed;
    }

    private async Task<IReadOnlyList<ParkedCommit>> WaitingAsync(string sessionId, CancellationToken cancellationToken)
    {
        List<ParkedCommit> parked = [.. ParkedCommits.In(await files.ReadRecordAsync(sessionId, cancellationToken)).Where(commit => commit is { Ready: true, LandedAt: null })];
        if (parked.Count == 0)
        {
            return parked;
        }

        var known = (await files.ReadOperatorAsync(sessionId, cancellationToken)).Committed.Select(row => (row.Id, row.WrittenAt)).ToHashSet();
        return [.. parked.Where(commit => !known.Contains((commit.Id, commit.WrittenAt)))];
    }

    private async Task<SyncState> FetchAsync(SyncState state, CancellationToken cancellationToken)
    {
        var changes = await api.ChangesAsync(state.Revision, cancellationToken);
        if (changes.Revision == state.Revision)
        {
            return state;
        }

        if (changes.Revision < state.Revision)
        {
            return await SaveAsync(SyncState.NeverSynced, cancellationToken);
        }

        var answered = changes.Answered.ToLookup(row => row.SessionId, StringComparer.Ordinal);
        var asked = changes.Asked.ToLookup(row => row.SessionId, StringComparer.Ordinal);
        var committed = changes.Committed.ToLookup(row => row.SessionId, StringComparer.Ordinal);
        foreach (var sessionId in state.Sent.Keys.Where(sessionId => answered.Contains(sessionId) || asked.Contains(sessionId) || committed.Contains(sessionId)))
        {
            await MergeAsync(sessionId, answered[sessionId], asked[sessionId], committed[sessionId], cancellationToken);
        }

        return await SaveAsync(state with { Revision = changes.Revision }, cancellationToken);
    }

    private async Task MergeAsync(string sessionId, IEnumerable<OperatorRow> answered, IEnumerable<OperatorRow> asked, IEnumerable<CommittedRow> committed, CancellationToken cancellationToken)
    {
        var held = await files.ReadOperatorAsync(sessionId, cancellationToken);
        await files.WriteOperatorAsync(sessionId, held.With(answered, asked).With(committed), cancellationToken);
    }

    private async Task<SyncState> SaveAsync(SyncState state, CancellationToken cancellationToken)
    {
        await files.WriteStateAsync(state, cancellationToken);
        return state;
    }
}
