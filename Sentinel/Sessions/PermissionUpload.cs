namespace Sentinel.Sessions;

using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PermissionUpload(string Id, string Tool, string Detail, DateTimeOffset RequestedAt, DateTimeOffset? ClosedAt);
