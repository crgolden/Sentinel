namespace Sentinel.RunResults;

using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<StepVerdict>))]
public enum StepVerdict
{
    Passed,
    Failed,
    Carried,
    NotRun,
    NotReached,
}
