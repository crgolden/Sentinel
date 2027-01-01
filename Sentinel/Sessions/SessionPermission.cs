namespace Sentinel.Sessions;

using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionPermission(
    string SessionId,
    string Id,
    string Tool,
    string Detail,
    DateTimeOffset RequestedAt,
    DateTimeOffset? ClosedAt,
    PermissionDecision? Decision,
    DateTimeOffset? DecidedAt)
{
    public OperatorSignature? Signature { get; init; }

    [JsonIgnore]
    public bool IsOpen => ClosedAt is null && DecidedAt is null;
}
