namespace Sentinel.Machine;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mime;

public sealed class SessionApi(IHttpClientFactory httpClientFactory) : ISessionApi
{
    internal const string ClientName = nameof(SessionApi);

    private const string Route = "api/agent-sessions";

    private const string ChangesAfter = "changes?after=";

    public async Task<string?> UploadAsync(string sessionId, byte[] content, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        using var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);
        using var response = await client.PutAsync(SessionPath(sessionId), body, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }

        response.EnsureSuccessStatusCode();
        return null;
    }

    public async Task<StoredSession?> FindAsync(string sessionId, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        using var response = await client.GetAsync(SessionPath(sessionId), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<StoredSession>(cancellationToken);
    }

    public async Task<OperatorChanges> ChangesAsync(long after, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        var changesPath = new Uri($"{Route}/{ChangesAfter}{after.ToString(CultureInfo.InvariantCulture)}", UriKind.Relative);
        return await client.GetFromJsonAsync<OperatorChanges>(changesPath, cancellationToken)
            ?? throw new InvalidOperationException("The changes came back empty.");
    }

    private static Uri SessionPath(string sessionId) => new($"{Route}/{Uri.EscapeDataString(sessionId)}", UriKind.Relative);
}
