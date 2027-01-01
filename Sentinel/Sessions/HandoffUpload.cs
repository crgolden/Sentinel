namespace Sentinel.Sessions;

using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HandoffUpload(string Id, string ToSessionId, string Summary, string Detail, DateTimeOffset HandedAt);
