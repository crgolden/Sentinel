namespace Sentinel.Sessions;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SessionReport(string Id, string Kind, string Title, string Summary, DateTimeOffset ProducedAt)
{
    [AllowNull]
    public IReadOnlyList<ReportFinding> Findings { get => field; init => field = value ?? []; } = [];
}
