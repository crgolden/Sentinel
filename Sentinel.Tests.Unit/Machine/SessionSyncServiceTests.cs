namespace Sentinel.Tests.Unit.Machine;

using Microsoft.Extensions.Options;
using Moq;
using Sentinel.Machine;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionSyncServiceTests : IDisposable
{
    private readonly Mock<ISessionFiles> _files = new(MockBehavior.Strict);
    private readonly Mock<ISessionApi> _api = new(MockBehavior.Strict);
    private readonly TimerSignalingTimeProvider _timeProvider = new();
    private readonly SyncOptions _options = new(Generated.NewText(), Generated.NewCount(), Generated.NewCount());
    private readonly List<SyncStatus> _statuses = [];
    private readonly ActivityListener _listener;
    private readonly SessionSyncService _service;

    public SessionSyncServiceTests()
    {
        _files.Setup(files => files.SessionIds()).Returns([]);
        _files.Setup(files => files.RestoreRequests()).Returns([]);
        _api.Setup(api => api.SessionIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _listener = new ActivityListener(_api.Object, _timeProvider, Options.Create(_options));
        _files.Setup(files => files.WriteStatusAsync(Capture.In(_statuses), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _service = new SessionSyncService(new SessionSync(_files.Object, _api.Object, Mock.Of<ICommitHistory>(MockBehavior.Strict)), _listener, _files.Object, _timeProvider);
    }

    [Fact]
    public async Task Sync_Succeeds_RecordsTheTimeAndNoFailure()
    {
        // Arrange
        Hold(SyncState.NeverSynced);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new SyncStatus(_timeProvider.GetUtcNow(), null, false, null), Assert.Single(_statuses));
    }

    [Fact]
    public async Task Sync_ServerUnreachable_RecordsTheTimeAndTheFailure()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        _files.Setup(files => files.ReadStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(SyncState.NeverSynced);
        _api.Setup(api => api.ChangesAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        var status = Assert.Single(_statuses);
        Assert.Equal((_timeProvider.GetUtcNow(), failure.Message), (status.CheckedAt, status.Failure));
    }

    [Fact]
    public async Task Sync_RecordStillRefused_RecordsTheReason()
    {
        // Arrange
        var sessionId = Generated.NewLettersOnlyToken();
        var refusal = new RefusedUpload(Generated.NewText(), Generated.NewMessageText());
        _files.Setup(files => files.SessionIds()).Returns([sessionId]);
        _files.Setup(files => files.ReadRecordAsync(sessionId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _files.Setup(files => files.WriteStateAsync(It.IsAny<SyncState>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _api.Setup(api => api.UploadAsync(sessionId, It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync(refusal.Reason);
        Hold(SyncState.NeverSynced.WithRefused(sessionId, refusal));

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(refusal.Reason, Assert.Single(_statuses).Failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sync_StatusCannotBeWritten_DoesNotThrow()
    {
        // Arrange
        Hold(SyncState.NeverSynced);
        _files.Setup(files => files.WriteStatusAsync(It.IsAny<SyncStatus>(), It.IsAny<CancellationToken>())).Returns(Task.FromException(new IOException(Generated.NewMessageText())));

        // Act
        var failure = await Record.ExceptionAsync(() => _service.SyncAsync(TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(failure);
    }

    [Fact]
    public async Task Start_TimerTicks_SyncsAgain()
    {
        // Arrange
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Hold(SyncState.NeverSynced);
        _files.SetupSequence(files => files.WriteStatusAsync(It.IsAny<SyncStatus>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Returns(() =>
            {
                second.SetResult();
                return Task.CompletedTask;
            })
            .Returns(Task.CompletedTask);

        // Act
        await _service.StartAsync(TestContext.Current.CancellationToken);
        await _timeProvider.FirstTimerCreated;
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.IntervalSeconds));
        await second.Task.WaitAsync(TestContext.Current.CancellationToken);
        await _service.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(second.Task.IsCompletedSuccessfully);
    }

    public void Dispose()
    {
        _service.Dispose();
        _listener.Dispose();
    }

    private void Hold(SyncState state)
    {
        _files.Setup(files => files.ReadStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(state);
        _api.Setup(api => api.ChangesAsync(state.Revision, It.IsAny<CancellationToken>())).ReturnsAsync(new OperatorChanges(state.Revision, [], []));
    }
}
