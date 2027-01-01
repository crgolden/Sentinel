namespace Sentinel.Tests.Unit.Machine;

using System.Net;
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
    private readonly SyncOptions _options = new(Generated.NewText(), Generated.NewCount(), Generated.NewCount(), Generated.NewCount());
    private readonly List<SyncStatus> _statuses = [];
    private readonly List<MachineReport> _checkIns = [];
    private readonly Mock<IRunQueueApi> _runQueueApi = new(MockBehavior.Strict);
    private readonly Mock<IRunQueueFiles> _runQueueFiles = new(MockBehavior.Strict);
    private readonly RunQueueCarrier _runQueue;
    private readonly Mock<ICommandApi> _commandApi = new(MockBehavior.Strict);
    private readonly CommandCarrier _commands;
    private readonly Mock<IOutputSource> _runResultSource = new(MockBehavior.Strict);
    private readonly OutputReporter _runResults;
    private readonly ActivityListener _listener;
    private readonly SessionSyncService _service;

    public SessionSyncServiceTests()
    {
        _files.Setup(files => files.SessionIds()).Returns([]);
        _files.Setup(files => files.RestoreRequests()).Returns([]);
        _files.Setup(files => files.Reports()).Returns([]);
        _api.Setup(api => api.SessionIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _api.Setup(api => api.CheckInAsync(Capture.In(_checkIns), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _listener = new ActivityListener(_api.Object, _timeProvider, Options.Create(_options));
        _files.Setup(files => files.WriteStatusAsync(Capture.In(_statuses), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _runQueueFiles.Setup(files => files.ReadStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(RunQueueState.Unknown);
        _runQueueFiles.Setup(files => files.WriteStateAsync(It.IsAny<RunQueueState>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _runQueueApi.Setup(api => api.SendAsync(It.IsAny<RunQueueAction>(), It.IsAny<CancellationToken>())).ReturnsAsync(RunQueue.Idle);
        _runQueue = new RunQueueCarrier(_runQueueApi.Object, _runQueueFiles.Object, TimeProvider.System, Options.Create(new RunQueueOptions(Generated.NewText(), Generated.NewCount())));
        _commands = new CommandCarrier(_commandApi.Object, Mock.Of<ICommandProgram>(MockBehavior.Strict));
        _runResults = new OutputReporter(_runResultSource.Object, Mock.Of<IOutputApi>(MockBehavior.Strict), TimeProvider.System, new RunResultOptions(Generated.NewCount()));
        _service = new SessionSyncService(new SessionSync(_files.Object, _api.Object, Mock.Of<ICommitHistory>(MockBehavior.Strict)), _runQueue, _commands, [_runResults], _listener, new StatusReporter(_files.Object, _api.Object, _timeProvider, Options.Create(_options)));
    }

    [Fact]
    public async Task Sync_RunQueueUnreachable_RecordsAProblemAndNoFailure()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        Hold(SyncState.NeverSynced);
        _runQueueApi.Setup(api => api.SendAsync(It.IsAny<RunQueueAction>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        var status = Assert.Single(_statuses);
        Assert.Equal((null, failure.Message), (status.Failure, status.Problems));
    }

    [Fact]
    public async Task Sync_RunResultsFailed_RecordsAProblemAndNoFailure()
    {
        // Arrange
        var failure = new InvalidOperationException(Generated.NewMessageText());
        Hold(SyncState.NeverSynced);
        _runResultSource.Setup(source => source.ReadAsync(It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        await _runResults.ReportAsync(TestContext.Current.CancellationToken);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        var status = Assert.Single(_statuses);
        Assert.Equal((null, failure.Message), (status.Failure, status.Problems));
    }

    [Fact]
    public async Task Sync_CommandsFailed_RecordsAProblemAndNoFailure()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        Hold(SyncState.NeverSynced);
        _commandApi.Setup(api => api.TakeAsync(It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        await _commands.CarryOutAsync(TestContext.Current.CancellationToken);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        var status = Assert.Single(_statuses);
        Assert.Equal((null, failure.Message), (status.Failure, status.Problems));
    }

    [Fact]
    public async Task Sync_SomethingChanged_AsksForCommands()
    {
        // Arrange
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Hold(SyncState.NeverSynced);
        _commandApi.Setup(api => api.TakeAsync(It.IsAny<CancellationToken>())).Callback(asked.SetResult).ReturnsAsync((TakenCommand?)null);
        await _commands.StartAsync(TestContext.Current.CancellationToken);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        await asked.Task.WaitAsync(TestContext.Current.CancellationToken);
        await _commands.StopAsync(TestContext.Current.CancellationToken);
        _commandApi.Verify(api => api.TakeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Sync_Succeeds_RecordsTheTimeAndNoFailure()
    {
        // Arrange
        Hold(SyncState.NeverSynced);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new SyncStatus(_timeProvider.GetUtcNow(), null, null, false, null), Assert.Single(_statuses));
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
    public async Task Sync_RecordStillRefused_RecordsAProblemAndNoFailure()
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
        var status = Assert.Single(_statuses);
        Assert.Null(status.Failure);
        Assert.Contains(refusal.Reason, status.Problems, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sync_ServerFailsOnOneRecord_RecordsAProblemAndNoFailure()
    {
        // Arrange
        var sessionId = Generated.NewLettersOnlyToken();
        var failure = new HttpRequestException(Generated.NewMessageText(), null, HttpStatusCode.InternalServerError);
        _files.Setup(files => files.SessionIds()).Returns([sessionId]);
        _files.Setup(files => files.ReadRecordAsync(sessionId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _api.Setup(api => api.UploadAsync(sessionId, It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        Hold(SyncState.NeverSynced);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        var status = Assert.Single(_statuses);
        Assert.Null(status.Failure);
        Assert.Contains(failure.Message, status.Problems, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sync_ReportRefused_RecordsAProblemAndNoFailure()
    {
        // Arrange
        var report = new ReportFile(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewText());
        var refusal = Generated.NewMessageText();
        Hold(SyncState.NeverSynced.With(report, new SentReport(report.Version, refusal)));

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        var status = Assert.Single(_statuses);
        Assert.Null(status.Failure);
        Assert.Contains(refusal, status.Problems, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sync_NothingNewAndNoCheckInDue_DoesNotCheckIn()
    {
        // Arrange
        Hold(SyncState.NeverSynced);
        await _service.SyncAsync(TestContext.Current.CancellationToken);
        _checkIns.Clear();

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(_checkIns);
    }

    [Fact]
    public async Task Sync_NothingNewAndACheckInDue_ChecksIn()
    {
        // Arrange
        Hold(SyncState.NeverSynced);
        await _service.SyncAsync(TestContext.Current.CancellationToken);
        _checkIns.Clear();
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.CheckInSeconds));

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(_checkIns);
    }

    [Fact]
    public async Task Sync_NewProblem_ChecksInWithItAtOnce()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        Hold(SyncState.NeverSynced);
        await _service.SyncAsync(TestContext.Current.CancellationToken);
        _runQueueApi.Setup(api => api.SendAsync(It.IsAny<RunQueueAction>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([null, failure.Message], _checkIns.Select(report => report.Problems));
    }

    [Fact]
    public async Task Sync_CheckInFails_RecordsTheFailure()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        Hold(SyncState.NeverSynced);
        _api.Setup(api => api.CheckInAsync(It.IsAny<MachineReport>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        await _service.SyncAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(failure.Message, Assert.Single(_statuses).Failure);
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
        _commands.Dispose();
        _runQueue.Dispose();
    }

    private void Hold(SyncState state)
    {
        _files.Setup(files => files.ReadStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(state);
        _api.Setup(api => api.ChangesAsync(state.Revision, It.IsAny<CancellationToken>())).ReturnsAsync(new OperatorChanges(state.Revision, [], []));
    }
}
