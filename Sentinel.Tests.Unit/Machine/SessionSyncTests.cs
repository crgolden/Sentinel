namespace Sentinel.Tests.Unit.Machine;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Moq;
using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class SessionSyncTests
{
    private readonly Mock<ISessionFiles> _files = new(MockBehavior.Strict);
    private readonly Mock<ISessionApi> _api = new(MockBehavior.Strict);
    private readonly Mock<ICommitHistory> _history = new(MockBehavior.Strict);
    private readonly SessionSync _sync;
    private readonly string _sessionId = Generated.NewLettersOnlyToken();
    private readonly string _checkout = Generated.NewText();
    private readonly byte[] _content = JsonSerializer.SerializeToUtf8Bytes(new ParkedCommits(), JsonSerializerOptions.Web);
    private readonly string _digest;
    private readonly long _revision = Generated.NewCount();

    public SessionSyncTests()
    {
        _sync = new SessionSync(_files.Object, _api.Object, _history.Object);
        _digest = Convert.ToHexString(SHA256.HashData(_content));
    }

    [Fact]
    public async Task RunOnce_RecordAlreadySent_UploadsNothing()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        NoChanges();

        // Act
        await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        var state = await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        var state = await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        var state = await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        var state = await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([arrived, other], Assert.Single(written).Answered);
        Assert.Equal(changes.Revision, state.Revision);
    }

    [Fact]
    public async Task RunOnce_NewDecision_ReachesTheOperatorFile()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        var decided = Row(_sessionId);
        var written = CaptureOperatorFile(OperatorFile.NothingYet);
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(new OperatorChanges(_revision + 1, [], []) { Decided = [decided] });

        // Act
        await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([decided], Assert.Single(written).Decided);
    }

    [Fact]
    public async Task RunOnce_ChangeForASessionNotHere_WritesNoFile()
    {
        // Arrange
        Hold(State());
        var changes = new OperatorChanges(_revision + 1, [], [Row(Generated.NewLettersOnlyToken())]);
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(changes);

        // Act
        var state = await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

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
        var state = await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(SyncState.NeverSynced, state);
    }

    [Fact]
    public async Task RunOnce_NoFetchOwed_AsksForNoChanges()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest), _sessionId);

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _api.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunOnce_NothingEverSynced_RestoresEverySessionOfTheMachine()
    {
        // Arrange
        Hold(SyncState.NeverSynced);
        var stored = Stored(Row(_sessionId));
        _api.Setup(api => api.SessionIdsAsync(TestContext.Current.CancellationToken)).ReturnsAsync([_sessionId]);
        HoldOnServer(stored);

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _files.Verify(files => files.RestoreRecordAsync(_sessionId, stored.Record, TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task RunOnce_StoredIdThatIsNoFileName_IsNotRestored()
    {
        // Arrange
        Hold(SyncState.NeverSynced);
        var outside = $"{Path.DirectorySeparatorChar}{_sessionId}";
        _api.Setup(api => api.SessionIdsAsync(TestContext.Current.CancellationToken)).ReturnsAsync([outside]);

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.FindAsync(outside, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunOnce_RestoreRequested_RestoresTheRecordAndClosesTheRequest()
    {
        // Arrange
        Hold(State());
        var stored = Stored(Row(_sessionId));
        Request();
        HoldOnServer(stored);
        _api.Setup(api => api.MoveHereAsync(_sessionId, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.MoveHereAsync(_sessionId, TestContext.Current.CancellationToken), Times.Once);
        _files.Verify(files => files.RestoreRecordAsync(_sessionId, stored.Record, TestContext.Current.CancellationToken), Times.Once);
        _files.Verify(files => files.CloseRestoreRequest(_sessionId), Times.Once);
    }

    [Fact]
    public async Task RunOnce_RestoreRequestedForARecordHere_OnlyClosesTheRequest()
    {
        // Arrange
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        Request();

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _files.Verify(files => files.CloseRestoreRequest(_sessionId), Times.Once);
        _api.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunOnce_OneUploadFailsOnTheServer_SendsTheNextAndNamesTheFailure()
    {
        // Arrange
        var next = Generated.NewLettersOnlyToken();
        Hold(State().WithSent(next, Generated.NewText()), _sessionId, next);
        _api.Setup(api => api.UploadAsync(_sessionId, _content, TestContext.Current.CancellationToken))
            .ThrowsAsync(new HttpRequestException(Generated.NewMessageText(), null, HttpStatusCode.InternalServerError));
        _api.Setup(api => api.UploadAsync(next, _content, TestContext.Current.CancellationToken)).ReturnsAsync((string?)null);

        // Act
        var run = () => _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        var failure = await Assert.ThrowsAsync<AggregateException>(run);
        Assert.Contains(_sessionId, failure.Message, StringComparison.Ordinal);
        _files.Verify(files => files.WriteStateAsync(It.Is<SyncState>(state => state.Knows(next, _digest)), TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task RunOnce_ReadyCommitOnOrigin_MarksItLandedAndFetchesTheChange()
    {
        // Arrange
        var commit = HoldCommit(OperatorFile.NothingYet);
        _history.Setup(history => history.OnOriginAsync(_checkout, commit.Message, commit.WrittenAt, TestContext.Current.CancellationToken)).ReturnsAsync(true);
        _api.Setup(api => api.LandAsync(_sessionId, commit.Id, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);
        var row = new CommittedRow(_sessionId, commit.Id, commit.WrittenAt, Generated.NewUtcTimestamp());
        var written = CaptureOperatorFile(OperatorFile.NothingYet);
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(new OperatorChanges(_revision + 1, [], []) { Committed = [row] });

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(row, Assert.Single(Assert.Single(written).Committed));
    }

    [Fact]
    public async Task RunOnce_CommitMarkedByTheOperatorAndOnOrigin_IsStillLanded()
    {
        // Arrange
        var commit = Commit();
        HoldCommit(OperatorFile.NothingYet.With([new MarkedRow(_sessionId, commit.Id, commit.WrittenAt, Generated.NewUtcTimestamp())]), commit);
        _history.Setup(history => history.OnOriginAsync(_checkout, commit.Message, commit.WrittenAt, TestContext.Current.CancellationToken)).ReturnsAsync(true);
        _api.Setup(api => api.LandAsync(_sessionId, commit.Id, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(new OperatorChanges(_revision, [], []));

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.LandAsync(_sessionId, commit.Id, TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task RunOnce_OperatorTookAMarkBack_ReplacesTheRowHeld()
    {
        // Arrange
        var marked = new MarkedRow(_sessionId, Generated.NewLettersOnlyToken(), Generated.NewUtcTimestamp(), Generated.NewUtcTimestamp());
        var takenBack = marked with { MarkedAt = null };
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        var written = CaptureOperatorFile(OperatorFile.NothingYet.With([marked]));
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(new OperatorChanges(_revision + 1, [], []) { Marked = [takenBack] });

        // Act
        await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(takenBack, Assert.Single(Assert.Single(written).Marked));
    }

    [Fact]
    public async Task RunOnce_ReadyCommitNotOnOrigin_MarksNothing()
    {
        // Arrange
        var commit = HoldCommit(OperatorFile.NothingYet);
        _history.Setup(history => history.OnOriginAsync(_checkout, commit.Message, commit.WrittenAt, TestContext.Current.CancellationToken)).ReturnsAsync(false);

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _api.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunOnce_CommitAlreadyKnownToHaveLanded_IsNotLookedUpAgain()
    {
        // Arrange
        var commit = Commit();
        HoldCommit(OperatorFile.NothingYet.With([new CommittedRow(_sessionId, commit.Id, commit.WrittenAt, Generated.NewUtcTimestamp())]), commit);

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _history.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunOnce_HandoffBetweenTwoSessionsHere_ReachesBoth()
    {
        // Arrange
        var receiver = Generated.NewLettersOnlyToken();
        Hold(State().WithSent(_sessionId, _digest).WithSent(receiver, _digest), _sessionId, receiver);
        var handoff = new HandoffRow(_sessionId, Generated.NewLettersOnlyToken(), receiver);
        List<string> told = [];
        _api.Setup(api => api.ChangesAsync(_revision, TestContext.Current.CancellationToken)).ReturnsAsync(new OperatorChanges(_revision + 1, [], []) { Handoffs = [handoff] });
        _files.Setup(files => files.ReadOperatorAsync(It.IsAny<string>(), TestContext.Current.CancellationToken)).ReturnsAsync(OperatorFile.NothingYet);
        _files.Setup(files => files.WriteOperatorAsync(Capture.In(told), It.Is<OperatorFile>(file => file.Handoffs.Contains(handoff)), TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);

        // Act
        await _sync.RunOnceAsync(true, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equivalent(new[] { _sessionId, receiver }, told, strict: true);
    }

    [Fact]
    public async Task RunOnce_ReportOfASentSession_IsSentOncePerVersion()
    {
        // Arrange
        var sent = new ReportFile(_sessionId, Generated.NewLettersOnlyToken(), Generated.NewText());
        var changed = sent with { Id = Generated.NewLettersOnlyToken() };
        Hold(State().WithSent(_sessionId, _digest).With(sent, new SentReport(sent.Version, null)), _sessionId);
        HoldReports(sent, changed);
        _api.Setup(api => api.SendReportAsync(changed, _content, TestContext.Current.CancellationToken)).ReturnsAsync(new SentReport(changed.Version, null));

        // Act
        var state = await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(state.Knows(changed));
        _api.Verify(api => api.SendReportAsync(sent, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunOnce_ReportTheServerDoesNotKnowYet_IsOwedStill()
    {
        // Arrange
        var report = new ReportFile(_sessionId, Generated.NewLettersOnlyToken(), Generated.NewText());
        Hold(State().WithSent(_sessionId, _digest), _sessionId);
        HoldReports(report);
        _api.Setup(api => api.SendReportAsync(report, _content, TestContext.Current.CancellationToken)).ReturnsAsync((SentReport?)null);

        // Act
        var state = await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(state.Knows(report));
    }

    [Fact]
    public async Task RunOnce_ReportOfARefusedSession_IsNotSent()
    {
        // Arrange
        Hold(State().WithRefused(_sessionId, new RefusedUpload(_digest, Generated.NewMessageText())), _sessionId);
        HoldReports(new ReportFile(_sessionId, Generated.NewLettersOnlyToken(), Generated.NewText()));

        // Act
        await _sync.RunOnceAsync(false, TestContext.Current.CancellationToken);

        // Assert
        _api.VerifyNoOtherCalls();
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
        _files.Setup(files => files.RestoreRequests()).Returns([]);
        _files.Setup(files => files.Reports()).Returns([]);
        _files.Setup(files => files.ReadStateAsync(TestContext.Current.CancellationToken)).ReturnsAsync(state);
        _files.Setup(files => files.ReadRecordAsync(It.IsIn(sessionIds), TestContext.Current.CancellationToken)).ReturnsAsync(_content);
        _files.Setup(files => files.WriteStateAsync(It.IsAny<SyncState>(), TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);
    }

    private void HoldReports(params ReportFile[] reports)
    {
        _files.Setup(files => files.Reports()).Returns(reports);
        _files.Setup(files => files.ReadReportAsync(It.IsAny<ReportFile>(), TestContext.Current.CancellationToken)).ReturnsAsync(_content);
    }

    private void Request()
    {
        _files.Setup(files => files.RestoreRequests()).Returns([_sessionId]);
        _files.Setup(files => files.CloseRestoreRequest(_sessionId));
    }

    private void HoldOnServer(StoredSession stored)
    {
        _api.Setup(api => api.FindAsync(_sessionId, TestContext.Current.CancellationToken)).ReturnsAsync(stored);
        _files.Setup(files => files.RestoreRecordAsync(_sessionId, stored.Record, TestContext.Current.CancellationToken)).Returns(Task.CompletedTask);
        CaptureOperatorFile(OperatorFile.NothingYet);
    }

    private ParkedCommit Commit() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        true,
        Generated.NewUtcTimestamp(),
        null,
        JsonSerializer.SerializeToElement(new Dictionary<string, string>(StringComparer.Ordinal) { [ParkedCommit.CheckoutName] = _checkout }));

    private ParkedCommit HoldCommit(OperatorFile known) => HoldCommit(known, Commit());

    private ParkedCommit HoldCommit(OperatorFile known, ParkedCommit commit)
    {
        var record = JsonSerializer.SerializeToUtf8Bytes(new ParkedCommits { CommitMessages = [commit] }, JsonSerializerOptions.Web);
        Hold(State().WithSent(_sessionId, Convert.ToHexString(SHA256.HashData(record))), _sessionId);
        _files.Setup(files => files.ReadRecordAsync(_sessionId, TestContext.Current.CancellationToken)).ReturnsAsync(record);
        _files.Setup(files => files.ReadOperatorAsync(_sessionId, TestContext.Current.CancellationToken)).ReturnsAsync(known);
        return commit;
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
