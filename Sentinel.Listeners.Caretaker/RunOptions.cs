namespace Sentinel.Listeners.Caretaker;

public sealed record RunOptions
{
    public IReadOnlyList<string> Command { get; init; } = [];

    public IReadOnlyList<string> Companion { get; init; } = [];

    public TimeSpan Limit { get; init; }

    public RunAccount? Account { get; init; }

    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
