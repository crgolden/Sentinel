namespace Sentinel.Sessions;

using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<TimelineKind>))]
public enum TimelineKind
{
    Operator,
    Agent,
    Tool,
    Failure,
}
