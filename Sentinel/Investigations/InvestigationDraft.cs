namespace Sentinel.Investigations;

public sealed record InvestigationDraft(
    string Repository,
    string? Branch,
    DraftStatus Status,
    string? Detail,
    IReadOnlyList<string> Files,
    string? Patch);
