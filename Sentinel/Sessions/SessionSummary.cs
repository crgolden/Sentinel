namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionSummary(
    string Id,
    string MachineId,
    string? Goal,
    DateTimeOffset StartedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset? EndedAt,
    DateTimeOffset? StoppedAt,
    long OpenItems,
    long OpenQuestions,
    long OpenPermissions,
    MachineStatus Machine)
{
    public DateTimeOffset? GoalAskedAt { get; init; }

    public DateTimeOffset? OverAt => StoppedAt ?? EndedAt;
}
