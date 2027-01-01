namespace Sentinel.Tests.Unit.Machine;

using System.Net;
using System.Net.ServerSentEvents;
using System.Text;
using System.Text.Json;
using Moq;
using Sentinel.Machine;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionApiTests
{
    private readonly string _sessionId = Generated.NewLettersOnlyToken();
    private readonly Uri _address = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;

    [Fact]
    public async Task Upload_Accepted_PutsTheRecordToItsSession()
    {
        // Arrange
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent, Generated.NewText());

        // Act
        var refusal = await Api(handler).UploadAsync(_sessionId, Content(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(refusal);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri(_address, $"{SessionApiConstants.SessionPathStart}{_sessionId}"), request.RequestUri);
    }

    [Fact]
    public async Task Upload_BadRequest_ReturnsTheReason()
    {
        // Arrange
        var reason = Generated.NewMessageText();
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.BadRequest, reason);

        // Act
        var refusal = await Api(handler).UploadAsync(_sessionId, Content(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(reason, refusal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Upload_NotDelivered_Throws(HttpStatusCode statusCode)
    {
        // Arrange
        var handler = StubHttpMessageHandler.Responding(statusCode, Generated.NewText());

        // Act
        var upload = () => Api(handler).UploadAsync(_sessionId, Content(), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<HttpRequestException>(upload);
    }

    [Fact]
    public async Task Find_UnknownSession_ReturnsNothing()
    {
        // Arrange
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound, Generated.NewText());

        // Act
        var stored = await Api(handler).FindAsync(_sessionId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(stored);
    }

    [Fact]
    public async Task Changes_RowWithFieldsOfItsOwn_KeepsThem()
    {
        // Arrange
        var after = Generated.NewCount();
        var field = Generated.NewJsonPropertyName();
        var row = new OperatorRow(_sessionId, Generated.NewLettersOnlyToken())
        {
            Fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [field] = JsonSerializer.SerializeToElement(Generated.NewMessageText()) },
        };
        var sent = new OperatorChanges(Generated.NewCount(), [row], []);
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.OK, JsonSerializer.Serialize(sent, JsonSerializerOptions.Web));

        // Act
        var changes = await Api(handler).ChangesAsync(after, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(sent.Revision, changes.Revision);
        Assert.Equal(row.Fields[field].GetString(), Assert.Single(changes.Answered).Fields[field].GetString());
        Assert.Equal(new Uri(_address, $"{SessionApiConstants.ChangesPathStart}{after}"), Assert.Single(handler.Requests).RequestUri);
    }

    [Fact]
    public async Task Land_Commit_PutsToItsLandedAddress()
    {
        // Arrange
        var commitId = Generated.NewLettersOnlyToken();
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent, Generated.NewText());

        // Act
        await Api(handler).LandAsync(_sessionId, commitId, TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri(_address, $"{SessionApiConstants.SessionPathStart}{_sessionId}{SessionApiConstants.CommitMessagesPath}{commitId}{SessionApiConstants.LandedPath}"), request.RequestUri);
    }

    [Fact]
    public async Task MoveHere_PutsToTheSessionsMachineAddress()
    {
        // Arrange
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent, Generated.NewText());

        // Act
        await Api(handler).MoveHereAsync(_sessionId, TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri(_address, $"{SessionApiConstants.SessionPathStart}{_sessionId}{SessionApiConstants.MachinePath}"), request.RequestUri);
    }

    [Fact]
    public async Task CheckIn_NotDelivered_Throws()
    {
        // Arrange
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.ServiceUnavailable, Generated.NewText());

        // Act
        var checkIn = () => Api(handler).CheckInAsync(new MachineReport(null), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<HttpRequestException>(checkIn);
        Assert.Equal(new Uri(_address, SessionApiConstants.StatusPath), Assert.Single(handler.Requests).RequestUri);
    }

    [Fact]
    public async Task SendReport_Accepted_RecordsTheVersionSent()
    {
        // Arrange
        var report = Report();
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent, Generated.NewText());

        // Act
        var sent = await Api(handler).SendReportAsync(report, Content(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new SentReport(report.Version, null), sent);
        Assert.Equal(HttpMethod.Put, Assert.Single(handler.Requests).Method);
    }

    [Fact]
    public async Task SendReport_ReportNotStoredYet_RecordsNothing()
    {
        // Arrange
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound, Generated.NewText());

        // Act
        var sent = await Api(handler).SendReportAsync(Report(), Content(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(sent);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge)]
    public async Task SendReport_Refused_KeepsTheReason(HttpStatusCode statusCode)
    {
        // Arrange
        var reason = Generated.NewMessageText();
        var handler = StubHttpMessageHandler.Responding(statusCode, reason);

        // Act
        var sent = await Api(handler).SendReportAsync(Report(), Content(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(reason, sent?.Refusal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Activity_Events_YieldsEachType()
    {
        // Arrange
        string[] types = [Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken()];
        using var stream = new MemoryStream();
        await SseFormatter.WriteAsync(types.Select(type => new SseItem<string>(Generated.NewLettersOnlyToken(), type)).ToAsyncEnumerable(), stream, TestContext.Current.CancellationToken);
        var handler = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Encoding.UTF8.GetString(stream.ToArray()));

        // Act
        var received = await Api(handler).ActivityAsync(TestContext.Current.CancellationToken).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(types, received);
    }

    private static byte[] Content() => Encoding.UTF8.GetBytes(Generated.NewText());

    private ReportFile Report() => new(_sessionId, Generated.NewLettersOnlyToken(), Generated.NewText());

    private SessionApi Api(StubHttpMessageHandler handler)
    {
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        factory.Setup(clients => clients.CreateClient(SessionApi.ClientName)).Returns(new HttpClient(handler, false) { BaseAddress = _address });
        return new SessionApi(factory.Object);
    }
}
