namespace Sentinel.Investigations;

using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<DraftStatus>))]
public enum DraftStatus
{
    Ready,
    Red,
    Ungated,
    Changed,
    Outdated,
    Released,
    Stray,
    Clean,
}
