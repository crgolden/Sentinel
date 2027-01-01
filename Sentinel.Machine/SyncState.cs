namespace Sentinel.Machine;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

public sealed record SyncState(long Revision, ImmutableDictionary<string, string> Sent, ImmutableDictionary<string, RefusedUpload> Refused)
{
    [AllowNull]
    public ImmutableDictionary<string, SentReport> Reports { get => field; init => field = value ?? NoReports; } = NoReports;

    internal static SyncState NeverSynced { get; } = new(0, ImmutableDictionary.Create<string, string>(StringComparer.Ordinal), ImmutableDictionary.Create<string, RefusedUpload>(StringComparer.Ordinal));

    private static ImmutableDictionary<string, SentReport> NoReports => ImmutableDictionary.Create<string, SentReport>(StringComparer.Ordinal);

    internal bool IsNew() => Revision == NeverSynced.Revision && Sent.IsEmpty && Refused.IsEmpty;

    internal bool Knows(string sessionId, string digest) =>
        string.Equals(Sent.GetValueOrDefault(sessionId), digest, StringComparison.Ordinal)
        || string.Equals(Refused.GetValueOrDefault(sessionId)?.Digest, digest, StringComparison.Ordinal);

    internal bool Knows(ReportFile report) =>
        string.Equals(Reports.GetValueOrDefault(report.Key)?.Version, report.Version, StringComparison.Ordinal);

    internal bool Holds(ReportFile report) => Sent.ContainsKey(report.SessionId) && !Refused.ContainsKey(report.SessionId);

    internal SyncState With(ReportFile report, SentReport sent) =>
        this with { Reports = Reports.SetItem(report.Key, sent) };

    internal SyncState WithSent(string sessionId, string digest) =>
        this with { Sent = Sent.SetItem(sessionId, digest), Refused = Refused.Remove(sessionId) };

    internal SyncState WithRefused(string sessionId, RefusedUpload refusal) =>
        this with { Refused = Refused.SetItem(sessionId, refusal) };

    internal SyncState Without(string sessionId) =>
        this with { Sent = Sent.Remove(sessionId), Refused = Refused.Remove(sessionId) };
}
