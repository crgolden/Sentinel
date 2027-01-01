namespace Sentinel.Listeners.Caretaker;

using System.Diagnostics.CodeAnalysis;

public sealed record RunOutcome
{
    public required RunOutcomeKind Kind { get; init; }

    public string? Reply { get; init; }

    public string? Failure { get; init; }

    public string? Question { get; init; }

    public DateTimeOffset? RetryAt { get; init; }

    [AllowNull]
    public IReadOnlyList<FollowUp> FollowUps { get => field; init => field = value ?? []; } = [];

    internal static RunOutcome Failed(string failure) => new() { Kind = RunOutcomeKind.Failed, Failure = failure };
}
