namespace Sentinel.Listeners.Caretaker;

using System.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

public sealed class CredentialProxy(Upstreams upstreams, IHttpClientFactory httpClientFactory, CaretakerTelemetry telemetry)
{
    internal const string ClientName = "upstreams";

    private static readonly IReadOnlyList<string> PassedHeaders = [HeaderNames.Accept, HeaderNames.UserAgent];

    internal async Task HandleAsync(HttpContext context)
    {
        var call = upstreams.Find(context.Request);
        using var activity = telemetry.StartUpstreamCall(context.Request, call?.Name);
        if (call is null)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
        else
        {
            await ForwardAsync(context, call, activity);
        }

        telemetry.UpstreamCallEnded(activity, call?.Name, context.Response.StatusCode);
    }

    private static HttpRequestMessage Request(HttpContext context, UpstreamCall call)
    {
        var request = new HttpRequestMessage(new HttpMethod(context.Request.Method), call.Target);
        if (context.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody ?? context.Request.ContentLength > 0)
        {
            request.Content = new StreamContent(context.Request.Body);
            request.Content.Headers.ContentLength = context.Request.ContentLength;
            request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentType, context.Request.ContentType);
        }

        foreach (var name in PassedHeaders)
        {
            request.Headers.TryAddWithoutValidation(name, context.Request.Headers[name].AsEnumerable());
        }

        request.Headers.TryAddWithoutValidation(call.Upstream.Header, call.Upstream.Credential);
        return request;
    }

    private static async Task<HttpResponseMessage?> SendAsync(HttpClient client, HttpRequestMessage request, Activity? activity, CancellationToken cancellationToken)
    {
        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            activity?.AddException(exception);
            return null;
        }
    }

    private async Task ForwardAsync(HttpContext context, UpstreamCall call, Activity? activity)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        using var request = Request(context, call);
        using var response = await SendAsync(client, request, activity, context.RequestAborted);
        if (response is null)
        {
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
            return;
        }

        context.Response.StatusCode = (int)response.StatusCode;
        context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
        await using var body = await response.Content.ReadAsStreamAsync(context.RequestAborted);
        await body.CopyToAsync(context.Response.Body, context.RequestAborted);
    }
}
