namespace Sentinel.Tests.Unit.Machine;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Moq;
using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class SessionSyncTests
{
    private readonly Mock<ISessionFiles> _files = new(MockBehavior.Strict);
    private readonly Mock<ISessionApi> _api = new(MockBehavior.Strict);
    private readonly SessionSync _sync;
    private readonly string _sessionId = Generated.NewLettersOnlyToken();
    private readonly byte[] _content = Encoding.UTF8.GetBytes(Generated.NewText());
    private readonly string _digest;
    private readonly long _revision = Generated.NewCount();

    public SessionSyncTests()
    {
        _sync = new SessionSync(_files.Object, _api.Object);
        _digest = Convert.ToHexString(SHA256.HashData(_content));
    }

    [Fact]
    public async Task RunOnce_RecordAlreadySent_UploadsNothing()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        NoChanges();

        // Act
        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunOnce_RecordAlreadyRefused_UploadsNothing()
    {
        // Arrange
        Hold(State().WithRefused(_sessionId, new RefusedUpload(_digest, Generated.NewMessageText())), _sessionId);
        NoChanges();

        // Act
        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunOnce_ChangedRecord_UploadsItAndForgetsTheRefusal()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, Generated.NewText()).WithRefused(_sessionId, new RefusedUpload(Generated.NewText(), Generated.NewMessageText())), _sessionId);
        _api.Setup(api => api.UploadAsync(_sessionId, _content, TestContext.Current.CancellationToken)).ReturnsAsync((string?)null);
        NoChanges();

        // Act
        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(_digest, state.Sent[_sessionId]);
        Assert.Empty(state.Refused);
    }

    [Fact]
    public async Task RunOnce_FirstUpload_WritesWhatTheOperatorAlreadyAnswered()
    {
        // Arrange
        Hold(State(), _sessionId);
        var answered = Row(_sessionId);
        _api.Setup(api => api.UploadAsync(_sessionId, _content, TestContext.Current.CancellationToken)).ReturnsAsync((string?)null);
        _api.Setup(api => api.FindAsync(_sessionId, TestContext.Current.CancellationToken)).ReturnsAsync(Stored(answered));
        var written = CaptureOperatorFile(OperatorFile.NothingYet);
        NoChanges();

        // Act
        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Same(answered, Assert.Single(Assert.Single(written).Answered));
    }

    [Fact]
    public async Task RunOnce_RefusedRecord_KeepsTheReasonAndUploadsTheNext()
    {
        // Arrange
        var next = Generated.NewLettersOnlyToken();
        var reason = Generated.NewMessageText();
        Hold(State().WithSent(next, Generated.NewText()), _sessionId, next);
        _api.Setup(api => api.UploadAsync(_sessionId, _content, TestContext.Current.CancellationToken)).ReturnsAsync(reason);
        _api.Setup(api => api.UploadAsync(next, _content, TestContext.Current.CancellationToken)).ReturnsAsync((string?)null);
        NoChanges();

        // Act
        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new RefusedUpload(_digest, reason), state.Refused[_sessionId]);
        Assert.Equal(_digest, state.Sent[next]);
    }

    [Fact]
    public async Task RunOnce_SentRecordMissing_RestoresIt()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest));
        var stored = Stored(Row(_sessionId));
        _api.Setup(api => api.FindAsync(_sessionId, TestContext.Current.CancellationToken)).ReturnsAsync(stored);
        _files.Setup(files => files.RestoreRecordAsync(_sessionId, stored.Record, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);
        CaptureOperatorFile(OperatorFile.NothingYet);
        NoChanges();

        // Act
        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        _files.Verify(files => files.RestoreRecordAsync(_sessionId, stored.Record, TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task RunOnce_MissingRecordTheServerDoesNotHold_IsForgotten()
    {
        // Arrange
        Hold(State().WithRefused(_sessionId, new RefusedUpload(_digest, Generated.NewMessageText())));
        _api.Setup(api => api.FindAsync(_sessionId, TestContext.Current.CancellationToken)).ReturnsAsync((StoredSession?)null);
        NoChanges();

        // Act
        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(state.Refused);
    }

    [Fact]
    public async Task RunOnce_NewAnswer_ReplacesTheHeldRowAndKeepsTheRest()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        var held = Row(_sessionId);
        var other = Row(_sessionId);
        var arrived = held with { Fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal) };
        var written = CaptureOperatorFile(new OperatorFile([held, other], []));
        var changes = new OperatorChanges(_revision + 1, [arrived], []);
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(changes);

        // Act
        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([arrived, other], Assert.Single(written).Answered);
        Assert.Equal(changes.Revision, state.Revision);
    }

    [Fact]
    public async Task RunOnce_ChangeForASessionNotHere_WritesNoFile()
    {
        // Arrange
        Hold(State());
        var changes = new OperatorChanges(_revision + 1, [], [Row(Generated.NewLettersOnlyToken())]);
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(changes);

        // Act
        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(changes.Revision, state.Revision);
        _files.Verify(files => files.WriteOperatorAsync(It.IsAny<string>(), It.IsAny<OperatorFile>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunOnce_ServerBehindTheLastRevision_StartsOver()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(new OperatorChanges(_revision - 1, [], []));

        // Act
        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(SyncState.NeverSynced, state);
    }

    private static OperatorRow Row(string sessionId) => new(sessionId, Generated.NewLettersOnlyToken())
    {
        Fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [Generated.NewJsonPropertyName()] = JsonSerializer.SerializeToElement(Generated.NewMessageText()) },
    };

    private static StoredSession Stored(params OperatorRow[] answered) => new(JsonSerializer.SerializeToElement(Generated.NewText()), answered, []);

    private SyncState State() => SyncState.NeverSynced with { Revision = _revision };

    private void Hold(SyncState state, params string[] sessionIds)
    {
        _files.Setup(files => files.SessionIds()).Returns(sessionIds);
        _files.Setup(files => files.ReadStateAsync(TestContext.Current.CancellationToken)).ReturnsAsync(state);
        _files.Setup(files => files.ReadRecordAsync(It.IsIn(sessionIds), TestContext.Current.CancellationToken)).ReturnsAsync(_content);
        _files.Setup(files => files.WriteStateAsync(It.IsAny<SyncState>(), TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);
    }

    private void NoChanges() =>
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(new OperatorChanges(_revision, [], []));

    private List<OperatorFile> CaptureOperatorFile(OperatorFile held)
    {
        List<OperatorFile> written = [];
        _files.Setup(files => files.ReadOperatorAsync(_sessionId, TestContext.Current.CancellationToken)).ReturnsAsync(held);
        _files.Setup(files => files.WriteOperatorAsync(_sessionId, Capture.In(written), TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);
        return written;
    }
}
