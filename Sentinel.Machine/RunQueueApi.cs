namespace Sentinel.Machine;

using System.Net.Http.Json;

public sealed class RunQueueApi(IHttpClientFactory httpClientFactory) : IRunQueueApi
{
    private const string Route = "api/run-queue";

    private const string WaitingRoute = $"{Route}/waiting";

    private const string ActiveRoute = $"{Route}/active";

    private const string ExpireSegment = "expire";

    public async Task<RunQueue> SendAsync(RunQueueAction action, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(SessionApi.ClientName);
        using var request = Request(action);
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RunQueue>(cancellationToken)
            ?? throw new InvalidOperationException("The run queue came back empty.");
    }

    private static HttpRequestMessage Request(RunQueueAction action) => action.Kind switch
    {
        RunQueueActionKind.Join => new(HttpMethod.Put, WaitingPath(action)) { Content = JsonContent.Create(new { action.Repository }) },
        RunQueueActionKind.Leave => new(HttpMethod.Delete, WaitingPath(action)),
        RunQueueActionKind.Expire => new(HttpMethod.Post, $"{WaitingPath(action)}/{ExpireSegment}") { Content = JsonContent.Create(new { action.HeadSince }) },
        RunQueueActionKind.Start => new(HttpMethod.Put, ActiveRoute) { Content = JsonContent.Create(new { action.SessionId, action.Repository, StartedAt = action.At }) },
        RunQueueActionKind.HandOver => new(HttpMethod.Delete, ActiveRoute),
        _ => new(HttpMethod.Get, Route),
    };

    private static string WaitingPath(RunQueueAction action) =>
        $"{WaitingRoute}/{Uri.EscapeDataString(action.SessionId ?? throw new ArgumentException($"'{action.Kind}' names no session.", nameof(action)))}";
}
