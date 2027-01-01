namespace Sentinel.Sessions;

using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<PermissionDecision>))]
public enum PermissionDecision
{
    Allow,
    Deny,
}
