namespace Sentinel.Sessions;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SessionState(string SessionId, DateTimeOffset? StoppedAt)
{
    [AllowNull]
    public IReadOnlyList<TimelineEntry> Timeline { get => field; init => field = value ?? []; } = [];
}
