namespace Sentinel.Sessions;

using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record OperatorWords(OperatorWordsKind Kind, string SessionId, string Id, string Text, DateTimeOffset At, AnsweredQuestion? About)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RequestedPermission? Permission { get; init; }
}
