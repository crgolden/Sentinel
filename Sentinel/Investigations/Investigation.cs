namespace Sentinel.Investigations;

public sealed record Investigation(
    string Id,
    string Summary,
    InvestigationStatus Status,
    string? Application,
    string? Cause,
    string? ClosedReason,
    DateTimeOffset OpenedAt,
    DateTimeOffset ChangedAt,
    IReadOnlyList<InvestigationRun> Runs,
    InvestigationDraft? Draft);
