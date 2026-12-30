namespace Sentinel.Sessions;

using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LogEntry(string Id, DateTimeOffset LoggedAt, string Summary, string Evidence);
