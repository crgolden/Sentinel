namespace Sentinel.Listeners.Caretaker;

internal sealed record UpstreamCall(string Name, Upstream Upstream, Uri Target);
