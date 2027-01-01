namespace Sentinel.Listeners.Caretaker;

public sealed record Schedule(string Name, string Body, TimeSpan Every, TimeOnly At)
{
    internal const string TimeSeparator = "@";

    internal static readonly TimeSpan Day = TimeSpan.FromDays(1);

    public IReadOnlyList<string> Check { get; init; } = [];

    internal static string? NameOf(CaretakerEvent sent) =>
        string.Equals(sent.Source, EventSource.Timer, StringComparison.Ordinal)
            ? sent.SourceId[..sent.SourceId.LastIndexOf(TimeSeparator, StringComparison.Ordinal)]
            : null;

    internal DateTimeOffset FirstDue(DateTimeOffset now)
    {
        var today = new DateTimeOffset(DateOnly.FromDateTime(now.UtcDateTime), At, TimeSpan.Zero);
        return today > now ? today : today + Day;
    }
}
