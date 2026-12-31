namespace Sentinel.Machine;

using System.Collections.Immutable;

public sealed record SyncState(long Revision, ImmutableDictionary<string, string> Sent, ImmutableDictionary<string, RefusedUpload> Refused)
{
    internal static SyncState NeverSynced { get; } = new(0, ImmutableDictionary.Create<string, string>(StringComparer.Ordinal), ImmutableDictionary.Create<string, RefusedUpload>(StringComparer.Ordinal));

    internal bool IsNew() => Revision == NeverSynced.Revision && Sent.IsEmpty && Refused.IsEmpty;

    internal bool Knows(string sessionId, string digest) =>
        string.Equals(Sent.GetValueOrDefault(sessionId), digest, StringComparison.Ordinal)
        || string.Equals(Refused.GetValueOrDefault(sessionId)?.Digest, digest, StringComparison.Ordinal);

    internal SyncState WithSent(string sessionId, string digest) =>
        this with { Sent = Sent.SetItem(sessionId, digest), Refused = Refused.Remove(sessionId) };

    internal SyncState WithRefused(string sessionId, RefusedUpload refusal) =>
        this with { Refused = Refused.SetItem(sessionId, refusal) };

    internal SyncState Without(string sessionId) =>
        this with { Sent = Sent.Remove(sessionId), Refused = Refused.Remove(sessionId) };
}
