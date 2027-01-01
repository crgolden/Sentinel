namespace Sentinel.Sessions;

using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SessionAsk(
    string SessionId,
    Guid Id,
    string Question,
    DateTimeOffset AskedAt,
    string? Reply,
    DateTimeOffset? RepliedAt)
{
    public OperatorSignature? Signature { get; init; }

    [JsonIgnore]
    public DateTimeOffset? ReadAt { get; init; }

    [JsonIgnore]
    public AskSource Source { get; init; }
}
