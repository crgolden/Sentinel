namespace Sentinel.Tests.Unit.Caretaker;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Sentinel.Listeners.Caretaker;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class EventWorkerTests : IDisposable
{
    private readonly Mock<IEventStore> _store = new(MockBehavior.Strict);
    private readonly Mock<IAgentRuns> _runs = new(MockBehavior.Strict);
    private readonly Mock<IWorkerLease> _lease = new(MockBehavior.Strict);
    private readonly RunningEvents _running = new();
    private readonly FakeTimeProvider _time = new();
    private readonly TelemetryHarness _harness = new();
    private readonly CaretakerTelemetry _telemetry;
    private readonly CancellationTokenSource _stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
    private readonly CaretakerEvent _claimed = CaretakerFixtures.Event(EventState.Running);
    private readonly List<RunOutcome> _finished = [];
    private readonly EventWorker _worker;

    public EventWorkerTests()
    {
        var options = Options.Create(CaretakerFixtures.Options());
        var pulse = new WorkerPulse(_time, options);
        _telemetry = new CaretakerTelemetry(_harness.MeterFactory, pulse);
        _lease.Setup(lease => lease.VerifyAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _lease.Setup(lease => lease.DisposeAsync()).Returns(ValueTask.CompletedTask);
        _store.Setup(store => store.TryLeadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_lease.Object);
        _store.Setup(store => store.RecoverAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _store.Setup(store => store.ScheduleAsync(It.IsAny<IReadOnlyList<Schedule>>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _store.Setup(store => store.AdvanceAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _store.SetupSequence(store => store.ClaimAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_claimed).ReturnsAsync((CaretakerEvent?)null);
        _store.Setup(store => store.ClaimOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync((CaretakerEvent?)null);
        _store.Setup(store => store.FindAsync(_claimed.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_claimed);
        _store.Setup(store => store.FinishAsync(It.IsAny<long>(), It.IsAny<RunOutcome>(), It.IsAny<CancellationToken>()))
            .Callback((long _, RunOutcome outcome, CancellationToken _) => _finished.Add(outcome))
            .Returns(_stop.CancelAsync);
        _worker = new EventWorker(_store.Object, _runs.Object, _running, pulse, _telemetry, _time, options, []);
    }

    public void Dispose()
    {
        _worker.Dispose();
        _stop.Dispose();
        _telemetry.Dispose();
        _harness.Dispose();
    }

    [Fact]
    public async Task Lead_RunCompletes_StoresItsOutcome()
    {
        // Arrange
        var outcome = new RunOutcome { Kind = RunOutcomeKind.Completed, Reply = Generated.NewMessageText() };
        _runs.Setup(runs => runs.RunAsync(It.Is<RunRequest>(request => request.SessionId == _claimed.SessionId), It.IsAny<CancellationToken>())).ReturnsAsync(outcome);

        // Act
        var stopped = await Record.ExceptionAsync(() => _worker.LeadAsync(_stop.Token));

        // Assert
        Assert.IsType<OperationCanceledException>(stopped, false);
        Assert.Equal(outcome, Assert.Single(_finished));
    }

    [Fact]
    public async Task Lead_OperatorsMessageDuringAnotherRun_RunsBesideIt()
    {
        // Arrange
        var outcome = new RunOutcome { Kind = RunOutcomeKind.Completed, Reply = Generated.NewMessageText() };
        var message = CaretakerFixtures.Event(EventState.Running) with { Id = _claimed.Id + Generated.NewCount() };
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RunUntilCancelled(started.SetResult);
        _store.SetupSequence(store => store.ClaimOperatorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(message).ReturnsAsync((CaretakerEvent?)null);
        _store.Setup(store => store.FindAsync(message.Id, It.IsAny<CancellationToken>())).ReturnsAsync(message);
        _runs.Setup(runs => runs.RunAsync(It.Is<RunRequest>(request => request.EventId == message.Id), It.IsAny<CancellationToken>())).Returns(async () =>
        {
            await started.Task;
            return outcome;
        });

        // Act
        var stopped = await Record.ExceptionAsync(() => _worker.LeadAsync(_stop.Token));

        // Assert
        Assert.IsType<OperationCanceledException>(stopped, false);
        Assert.Contains(outcome, _finished);
    }

    [Fact]
    public async Task Lead_RunThrows_StoresAFailureWithItsReason()
    {
        // Arrange
        var failure = new InvalidOperationException(Generated.NewMessageText());
        _runs.Setup(runs => runs.RunAsync(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        var stopped = await Record.ExceptionAsync(() => _worker.LeadAsync(_stop.Token));

        // Assert
        Assert.IsType<OperationCanceledException>(stopped, false);
        Assert.Equal(RunOutcome.Failed(failure.Message), Assert.Single(_finished));
    }

    [Fact]
    public async Task Lead_ServiceStopsDuringTheRun_PostponesTheEvent()
    {
        // Arrange
        RunUntilCancelled(_stop.Cancel);

        // Act
        var stopped = await Record.ExceptionAsync(() => _worker.LeadAsync(_stop.Token));

        // Assert
        Assert.IsType<OperationCanceledException>(stopped, false);
        Assert.Equal(RunOutcomeKind.Postponed, Assert.Single(_finished).Kind);
    }

    [Fact]
    public async Task Lead_LeaseLostDuringTheRun_PostponesTheEventAndReportsTheLoss()
    {
        // Arrange
        var lost = new InvalidOperationException(Generated.NewMessageText());
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RunUntilCancelled(started.SetResult);
        _lease.Setup(lease => lease.VerifyAsync(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            await started.Task;
            throw lost;
        });

        // Act
        var thrown = await Record.ExceptionAsync(() => _worker.LeadAsync(_stop.Token));

        // Assert
        Assert.Same(lost, thrown);
        Assert.Equal(RunOutcomeKind.Postponed, Assert.Single(_finished).Kind);
    }

    [Fact]
    public async Task Lead_OperatorCancelsTheRun_StoresNoOutcome()
    {
        // Arrange
        ClaimOnceThenStop();
        RunUntilCancelled(() => _running.Cancel(_claimed.Id));

        // Act
        var stopped = await Record.ExceptionAsync(() => _worker.LeadAsync(_stop.Token));

        // Assert
        Assert.IsType<OperationCanceledException>(stopped, false);
        Assert.Empty(_finished);
    }

    [Fact]
    public async Task Lead_OperatorCancelledBeforeTheRunStarted_StartsNoRun()
    {
        // Arrange
        ClaimOnceThenStop();
        _store.Setup(store => store.FindAsync(_claimed.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_claimed with { State = EventState.Cancelled });

        // Act
        var stopped = await Record.ExceptionAsync(() => _worker.LeadAsync(_stop.Token));

        // Assert
        Assert.IsType<OperationCanceledException>(stopped, false);
        _runs.VerifyNoOtherCalls();
        Assert.Empty(_finished);
    }

    [Fact]
    public async Task Lead_AnotherServiceLeads_ClaimsNothing()
    {
        // Arrange
        _store.Setup(store => store.TryLeadAsync(It.IsAny<CancellationToken>())).ReturnsAsync((IWorkerLease?)null);

        // Act
        await _worker.LeadAsync(_stop.Token);

        // Assert
        _store.Verify(store => store.ClaimAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private void ClaimOnceThenStop() =>
        _store.SetupSequence(store => store.ClaimAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(_claimed)
            .Returns(async () =>
            {
                await _stop.CancelAsync();
                return null;
            });

    private void RunUntilCancelled(Action started) =>
        _runs.Setup(runs => runs.RunAsync(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).Returns(async (RunRequest _, CancellationToken cancellationToken) =>
        {
            var cancelled = new TaskCompletionSource<RunOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var registration = cancellationToken.Register(() => cancelled.TrySetCanceled(cancellationToken));
            started();
            return await cancelled.Task;
        });
}
