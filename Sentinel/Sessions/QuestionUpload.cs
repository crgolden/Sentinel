namespace Sentinel.Sessions;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record QuestionUpload(
    string Id,
    string Question,
    string Context,
    string Recommendation,
    string Authority,
    DateTimeOffset AskedAt,
    DateTimeOffset? WithdrawnAt,
    string? WithdrawnReason)
{
    [AllowNull]
    public IReadOnlyList<string> Options { get => field; init => field = value ?? []; } = [];
}
