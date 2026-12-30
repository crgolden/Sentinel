namespace Sentinel.Sessions;

using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CommitMessage(
    string Id,
    string Repository,
    string Message,
    bool Ready,
    JsonElement Detail,
    DateTimeOffset WrittenAt,
    DateTimeOffset? LandedAt);
