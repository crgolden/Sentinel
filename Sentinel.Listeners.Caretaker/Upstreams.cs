namespace Sentinel.Listeners.Caretaker;

using System.Buffers;
using System.Net;

public sealed class Upstreams
{
    private static readonly SearchValues<char> Disguises = SearchValues.Create('%', '\\');

    private readonly int _port;
    private readonly IReadOnlyDictionary<string, Upstream> _named;

    public Upstreams(Uri endpoint, IReadOnlyDictionary<string, Upstream> named)
    {
        if (!endpoint.IsLoopback)
        {
            throw new InvalidOperationException($"'{SettingKeys.UpstreamEndpoint}' must be a loopback address.");
        }

        if (named.FirstOrDefault(upstream => !string.Equals(upstream.Value.Address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) && !upstream.Value.Address.IsLoopback) is { Key: { } exposed })
        {
            throw new InvalidOperationException($"The upstream '{exposed}' would send its credential unencrypted.");
        }

        _port = endpoint.Port;
        _named = named;
    }

    internal bool Serves(HttpContext context) => context.Connection.LocalPort == _port;

    internal UpstreamCall? Find(HttpRequest request)
    {
        if (request.HttpContext.Connection.LocalIpAddress is not { } local
            || !IPAddress.IsLoopback(local)
            || !IsLoopbackName(request.Host)
            || request.Path.Value.AsSpan().ContainsAny(Disguises))
        {
            return null;
        }

        foreach (var (name, upstream) in _named)
        {
            if (request.Path.StartsWithSegments($"/{name}", StringComparison.Ordinal, out var path)
                && upstream.Allow.Any(rule => rule.Allows(request.Method, path)))
            {
                return new UpstreamCall(name, upstream, Target(upstream.Address, path, request.QueryString));
            }
        }

        return null;
    }

    private static bool IsLoopbackName(HostString host) =>
        host.HasValue && new UriBuilder(Uri.UriSchemeHttp, host.Host).Uri.IsLoopback;

    private static Uri Target(Uri address, PathString path, QueryString query) =>
        new(address.GetLeftPart(UriPartial.Path).TrimEnd('/') + path.ToUriComponent() + query.ToUriComponent());
}
