namespace Sentinel.Machine;

using System.Net;
using System.Net.Http.Json;

public sealed class CommandApi(IHttpClientFactory httpClientFactory) : ICommandApi
{
    private const string Route = "api/session-commands";

    private const string TakeRoute = $"{Route}/take";

    private const string OutcomeSegment = "outcome";

    public async Task<TakenCommand?> TakeAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(SessionApi.ClientName);
        using var response = await client.PostAsync(new Uri(TakeRoute, UriKind.Relative), null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return response.StatusCode == HttpStatusCode.NoContent ? null : await response.Content.ReadFromJsonAsync<TakenCommand>(cancellationToken);
    }

    public async Task ReportAsync(Guid commandId, CommandReport report, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(SessionApi.ClientName);
        using var response = await client.PutAsJsonAsync($"{Route}/{commandId}/{OutcomeSegment}", report, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
