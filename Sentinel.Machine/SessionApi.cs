namespace Sentinel.Machine;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;

public sealed class SessionApi(IHttpClientFactory httpClientFactory) : ISessionApi
{
    internal const string ClientName = nameof(SessionApi);

    private const string Route = "api/agent-sessions";

    private const string StatusRoute = "api/machine-status";

    private const string MachineSegment = "machine";

    private const string ChangesAfter = "changes?after=";

    private const string ActivitySegment = "activity";

    private const string CommitMessagesSegment = "commit-messages";

    private const string LandedSegment = "landed";

    private const string ReportsSegment = "reports";

    private const string ContentSegment = "content";

    public async Task CheckInAsync(MachineReport report, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        using var response = await client.PutAsJsonAsync(new Uri(StatusRoute, UriKind.Relative), report, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task MoveHereAsync(string sessionId, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        using var response = await client.PutAsync(new Uri($"{SessionPath(sessionId)}/{MachineSegment}", UriKind.Relative), null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<string>> SessionIdsAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        return await client.GetFromJsonAsync<IReadOnlyList<string>>(new Uri(Route, UriKind.Relative), cancellationToken)
            ?? throw new InvalidOperationException("The session ids came back empty.");
    }

    public async Task LandAsync(string sessionId, string commitMessageId, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        var landedPath = new Uri($"{Route}/{Uri.EscapeDataString(sessionId)}/{CommitMessagesSegment}/{Uri.EscapeDataString(commitMessageId)}/{LandedSegment}", UriKind.Relative);
        using var response = await client.PutAsync(landedPath, null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async IAsyncEnumerable<string> ActivityAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        await using var stream = await client.GetStreamAsync(new Uri($"{Route}/{ActivitySegment}", UriKind.Relative), cancellationToken);
        await foreach (var item in SseParser.Create(stream).EnumerateAsync(cancellationToken))
        {
            yield return item.EventType;
        }
    }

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

    public async Task<SentReport?> SendReportAsync(ReportFile report, byte[] content, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        using var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Text.Html);
        var contentPath = new Uri($"{Route}/{Uri.EscapeDataString(report.SessionId)}/{ReportsSegment}/{Uri.EscapeDataString(report.Id)}/{ContentSegment}", UriKind.Relative);
        using var response = await client.PutAsync(contentPath, body, cancellationToken);
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotFound:
                return null;
            case HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge:
                return new SentReport(report.Version, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync(cancellationToken)}");
            default:
                response.EnsureSuccessStatusCode();
                return new SentReport(report.Version, null);
        }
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
