namespace Sentinel.Machine;

using System.Security.Cryptography;

public sealed class SessionSync(ISessionFiles files, ISessionApi api)
{
    public async Task<SyncState> RunOnceAsync(CancellationToken cancellationToken)
    {
        var sessionIds = files.SessionIds().ToHashSet(StringComparer.Ordinal);
        var state = await files.ReadStateAsync(cancellationToken);
        foreach (var sessionId in sessionIds)
        {
            state = await UploadAsync(state, sessionId, cancellationToken);
        }

        foreach (var sessionId in state.Sent.Keys.Union(state.Refused.Keys, StringComparer.Ordinal).Except(sessionIds, StringComparer.Ordinal))
        {
            state = await RestoreAsync(state, sessionId, cancellationToken);
        }

        return await FetchAsync(state, cancellationToken);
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
            await MergeAsync(sessionId, stored.Answered, stored.Asked, cancellationToken);
        }

        return await SaveAsync(state.WithSent(sessionId, digest), cancellationToken);
    }

    private async Task<SyncState> RestoreAsync(SyncState state, string sessionId, CancellationToken cancellationToken)
    {
        if (await api.FindAsync(sessionId, cancellationToken) is not { } stored)
        {
            return await SaveAsync(state.Without(sessionId), cancellationToken);
        }

        await MergeAsync(sessionId, stored.Answered, stored.Asked, cancellationToken);
        await files.RestoreRecordAsync(sessionId, stored.Record, cancellationToken);
        return state;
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
        foreach (var sessionId in state.Sent.Keys.Where(sessionId => answered.Contains(sessionId) || asked.Contains(sessionId)))
        {
            await MergeAsync(sessionId, answered[sessionId], asked[sessionId], cancellationToken);
        }

        return await SaveAsync(state with { Revision = changes.Revision }, cancellationToken);
    }

    private async Task MergeAsync(string sessionId, IEnumerable<OperatorRow> answered, IEnumerable<OperatorRow> asked, CancellationToken cancellationToken)
    {
        var held = await files.ReadOperatorAsync(sessionId, cancellationToken);
        await files.WriteOperatorAsync(sessionId, held.With(answered, asked), cancellationToken);
    }

    private async Task<SyncState> SaveAsync(SyncState state, CancellationToken cancellationToken)
    {
        await files.WriteStateAsync(state, cancellationToken);
        return state;
    }
}
