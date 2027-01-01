namespace Sentinel.Machine;

using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record HandoffRow(string SessionId, string Id, string ToSessionId)
{
    [JsonExtensionData]
    public IDictionary<string, JsonElement> Fields { get; init; } = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    internal bool Concerns(string sessionId) =>
        string.Equals(SessionId, sessionId, StringComparison.Ordinal) || string.Equals(ToSessionId, sessionId, StringComparison.Ordinal);
}
