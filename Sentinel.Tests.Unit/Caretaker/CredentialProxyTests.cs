namespace Sentinel.Tests.Unit.Caretaker;

using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Moq;
using Sentinel.Listeners.Caretaker;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class CredentialProxyTests : IDisposable
{
    private readonly string _name = Generated.NewLettersOnlyToken();
    private readonly string _path = $"/{Generated.NewLettersOnlyToken()}";
    private readonly string _tree = $"/{Generated.NewLettersOnlyToken()}";
    private readonly string _credential = Generated.NewSecretValue();
    private readonly string _answer = Generated.NewMessageText();
    private readonly Uri _endpoint = new UriBuilder(Uri.UriSchemeHttp, IPAddress.Loopback.ToString(), Generated.NewPortNumber()).Uri;
    private readonly Uri _address = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;
    private readonly TelemetryHarness _harness = new();
    private readonly CaretakerTelemetry _telemetry;
    private readonly StubHttpMessageHandler _upstream;

    public CredentialProxyTests()
    {
        _telemetry = new CaretakerTelemetry(_harness.MeterFactory, new WorkerPulse(TimeProvider.System, Options.Create(CaretakerFixtures.Options())));
        _upstream = StubHttpMessageHandler.Responding(HttpStatusCode.OK, _answer);
    }

    public void Dispose()
    {
        _upstream.Dispose();
        _telemetry.Dispose();
        _harness.Dispose();
    }

    [Fact]
    public async Task Handle_ListedCall_ReachesTheUpstreamWithItsCredential()
    {
        // Arrange
        var query = $"?{Generated.NewLettersOnlyToken()}={Generated.NewLettersOnlyToken()}";
        var context = Call(HttpMethods.Get, $"/{_name}{_path}");
        context.Request.QueryString = new QueryString(query);

        // Act
        await Proxy(_upstream).HandleAsync(context);

        // Assert
        var sent = Assert.Single(_upstream.Requests);
        Assert.Equal(new Uri(_address, _path + query), sent.RequestUri);
        Assert.Equal(_credential, Assert.Single(sent.Headers.GetValues(HeaderNames.Authorization)));
    }

    [Fact]
    public async Task Handle_CallNamingItsOwnCredential_SendsOnlyTheConfiguredOne()
    {
        // Arrange
        var context = Call(HttpMethods.Get, $"/{_name}{_path}");
        context.Request.Headers.Authorization = Generated.NewSecretValue();

        // Act
        await Proxy(_upstream).HandleAsync(context);

        // Assert
        Assert.Equal(_credential, Assert.Single(Assert.Single(_upstream.Requests).Headers.GetValues(HeaderNames.Authorization)));
    }

    [Fact]
    public async Task Handle_ListedCall_ReturnsWhatTheUpstreamAnswered()
    {
        // Arrange
        var context = Call(HttpMethods.Get, $"/{_name}{_tree}/{Generated.NewLettersOnlyToken()}");
        using var body = new MemoryStream();
        context.Response.Body = body;

        // Act
        await Proxy(_upstream).HandleAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(_answer, System.Text.Encoding.UTF8.GetString(body.ToArray()));
    }

    [Theory]
    [InlineData("/{0}{1}/{3}")]
    [InlineData("/{0}{2}")]
    [InlineData("/{0}{2}{3}")]
    [InlineData("/{0}{2}/%2e%2e/{3}")]
    [InlineData("/{0}{2}/..\\{3}")]
    [InlineData("/{0}{3}{1}")]
    [InlineData("{1}")]
    public async Task Handle_PathNotOnTheList_IsRefusedAndNeverSent(string path)
    {
        // Arrange
        var context = Call(HttpMethods.Get, string.Format(CultureInfo.InvariantCulture, path, _name, _path, _tree, Generated.NewLettersOnlyToken()));

        // Act
        await Proxy(_upstream).HandleAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Empty(_upstream.Requests);
    }

    [Fact]
    public async Task Handle_MethodNotOnTheList_IsRefusedAndNeverSent()
    {
        // Arrange
        var context = Call(HttpMethods.Delete, $"/{_name}{_path}");

        // Act
        await Proxy(_upstream).HandleAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Empty(_upstream.Requests);
    }

    [Fact]
    public async Task Handle_CallNamingAnotherHost_IsRefused()
    {
        // Arrange
        var context = Call(HttpMethods.Get, $"/{_name}{_path}");
        context.Request.Host = new HostString(Generated.NewHostname());

        // Act
        await Proxy(_upstream).HandleAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task Handle_CallFromTheNetwork_IsRefused()
    {
        // Arrange
        var context = Call(HttpMethods.Get, $"/{_name}{_path}");
        context.Connection.LocalIpAddress = IPAddress.Broadcast;

        // Act
        await Proxy(_upstream).HandleAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task Handle_RefusedCall_IsCounted()
    {
        // Arrange
        using var calls = _harness.Capture(CaretakerTelemetry.UpstreamCounterName);

        // Act
        await Proxy(_upstream).HandleAsync(Call(HttpMethods.Delete, $"/{_name}{_path}"));

        // Assert
        var expected = StatusCodes.Status403Forbidden.ToString(CultureInfo.InvariantCulture);
        Assert.Equal(expected, Assert.Single(calls.Measurements).Tags[CaretakerTelemetry.StatusTagName]);
    }

    [Fact]
    public async Task Handle_UpstreamUnreachable_IsABadGateway()
    {
        // Arrange
        using var unreachable = StubHttpMessageHandler.Throwing(new HttpRequestException(Generated.NewMessageText()));
        var context = Call(HttpMethods.Get, $"/{_name}{_path}");

        // Act
        await Proxy(unreachable).HandleAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status502BadGateway, context.Response.StatusCode);
    }

    [Fact]
    public void Upstreams_OnAnAddressOthersReach_AreRefused()
    {
        // Arrange
        var endpoint = new UriBuilder(Uri.UriSchemeHttp, Generated.NewHostname()).Uri;

        // Act
        var thrown = Record.Exception(() => new Upstreams(endpoint, new Dictionary<string, Upstream>(StringComparer.Ordinal)));

        // Assert
        Assert.IsType<InvalidOperationException>(thrown);
    }

    [Fact]
    public void Upstreams_SendingACredentialUnencrypted_AreRefused()
    {
        // Arrange
        var address = new UriBuilder(Uri.UriSchemeHttp, Generated.NewHostname()).Uri;
        var named = new Dictionary<string, Upstream>(StringComparer.Ordinal) { [_name] = new(address, HeaderNames.Authorization, _credential) };

        // Act
        var thrown = Record.Exception(() => new Upstreams(_endpoint, named));

        // Assert
        Assert.IsType<InvalidOperationException>(thrown);
    }

    private CredentialProxy Proxy(StubHttpMessageHandler handler)
    {
        var upstream = new Upstream(_address, HeaderNames.Authorization, _credential)
        {
            Allow = [new UpstreamRule(HttpMethods.Get, _path), new UpstreamRule(HttpMethods.Get, $"{_tree}/*")],
        };
        var clients = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        clients.Setup(factory => factory.CreateClient(CredentialProxy.ClientName)).Returns(() => new HttpClient(handler, false));
        return new CredentialProxy(new Upstreams(_endpoint, new Dictionary<string, Upstream>(StringComparer.Ordinal) { [_name] = upstream }), clients.Object, _telemetry);
    }

    private DefaultHttpContext Call(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Connection.LocalIpAddress = IPAddress.Loopback;
        context.Connection.LocalPort = _endpoint.Port;
        context.Request.Method = method;
        context.Request.Host = new HostString(_endpoint.Authority);
        context.Request.Path = new PathString(path);
        return context;
    }
}
