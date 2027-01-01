namespace Sentinel.Listeners.Caretaker;

public sealed class Upstream(Uri address, string header, string credential)
{
    public Uri Address { get; } = address;

    public string Header { get; } = header;

    public string Credential { get; } = credential;

    public IReadOnlyList<UpstreamRule> Allow { get; init; } = [];
}
