namespace Sentinel.Sessions;

using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SessionItem(
    string Id,
    string? Repository,
    string Summary,
    ItemState State,
    string? QuestionId,
    JsonElement Detail,
    DateTimeOffset UpdatedAt);
