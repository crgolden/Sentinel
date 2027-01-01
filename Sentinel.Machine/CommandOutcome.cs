namespace Sentinel.Machine;

using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<CommandOutcome>))]
public enum CommandOutcome
{
    Done,
    Refused,
    Failed,
}
