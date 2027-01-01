namespace Sentinel.Listeners.Caretaker;

public sealed record UpstreamRule(string Method, string Path)
{
    private const string AnythingBelow = "/*";

    internal bool Allows(string method, PathString path) =>
        string.Equals(Method, method, StringComparison.OrdinalIgnoreCase)
        && (Path.EndsWith(AnythingBelow, StringComparison.Ordinal)
            ? path.StartsWithSegments(Path[..^AnythingBelow.Length], StringComparison.Ordinal, out var below) && below.HasValue
            : string.Equals(Path, path.Value, StringComparison.Ordinal));
}
