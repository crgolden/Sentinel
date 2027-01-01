namespace Sentinel.RunResults;

public sealed record RunResult(
    string Repository,
    string Checkout,
    string? SessionId,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    RunVerdict Verdict,
    bool Current,
    IReadOnlyList<string> OutdatedBy,
    IReadOnlyList<RunStep> Steps);
