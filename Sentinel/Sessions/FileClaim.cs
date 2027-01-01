namespace Sentinel.Sessions;

using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileClaim(string Id, string Repository, IReadOnlyList<string> Paths, DateTimeOffset ClaimedAt, DateTimeOffset? ReleasedAt);
