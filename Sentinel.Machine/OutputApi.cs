namespace Sentinel.Machine;

using System.Net;
using System.Net.Mime;
using System.Text;

public sealed class OutputApi(IHttpClientFactory httpClientFactory, Uri route) : IOutputApi
{
    public static readonly Uri RunResults = new("api/run-results", UriKind.Relative);

    public static readonly Uri SessionStates = new("api/session-states", UriKind.Relative);

    public static readonly Uri Investigations = new("api/investigations", UriKind.Relative);

    public async Task<string?> SendAsync(string output, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(SessionApi.ClientName);
        using var body = new StringContent(output, Encoding.UTF8, MediaTypeNames.Application.Json);
        using var response = await client.PutAsync(route, body, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }

        response.EnsureSuccessStatusCode();
        return null;
    }
}
