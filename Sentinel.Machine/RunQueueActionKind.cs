namespace Sentinel.Machine;

using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<RunQueueActionKind>))]
public enum RunQueueActionKind
{
    List,
    Join,
    Leave,
    Expire,
    Start,
    HandOver,
}
