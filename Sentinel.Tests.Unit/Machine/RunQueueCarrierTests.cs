namespace Sentinel.Tests.Unit.Machine;

using System.Net;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class RunQueueCarrierTests : IDisposable
{
    private readonly Mock<IRunQueueApi> _api = new(MockBehavior.Strict);
    private readonly Mock<IRunQueueFiles> _files = new(MockBehavior.Strict);
    private readonly FakeTimeProvider _timeProvider = new();
    private readonly List<RunQueueState> _written = [];
    private readonly HttpRequestException _unreachable = new(Generated.NewMessageText());
    private readonly QueuedRun _waiting = new(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewUtcTimestamp(), Generated.NewUtcTimestamp());
    private readonly RunQueueRequest _join = new(RunQueueActionKind.Join, Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), null);
    private readonly RunQueueCarrier _carrier;

    public RunQueueCarrierTests()
    {
        _files.Setup(files => files.WriteStateAsync(Capture.In(_written), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _files.Setup(files => files.WriteTurnAsync(It.IsAny<QueuedRun>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _carrier = new RunQueueCarrier(_api.Object, _files.Object, _timeProvider, Options.Create(new RunQueueOptions(Generated.NewText(), Generated.NewCount())));
    }

    [Fact]
    public async Task Send_ServerAnswers_KeepsItsQueueAndNothingUnsent()
    {
        // Arrange
        var queue = new RunQueue(null, [_waiting]);
        Hold(RunQueueState.Unknown);
        _api.Setup(api => api.SendAsync(_join.ToAction(_timeProvider.GetUtcNow()), It.IsAny<CancellationToken>())).ReturnsAsync(queue);

        // Act
        var answer = await _carrier.SendAsync(_join, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((queue, null), (answer.Queue, answer.Failure));
        Assert.Equal((queue, true), (Assert.Single(_written).Confirmed, _written[0].Unsent.IsEmpty));
        Assert.False(_carrier.Behind);
    }

    [Fact]
    public async Task Send_ServerUnreachable_AnswersTheExpectedQueueAndKeepsTheAction()
    {
        // Arrange
        Hold(new RunQueueState(new RunQueue(null, [_waiting]), []));
        _api.Setup(api => api.SendAsync(It.IsAny<RunQueueAction>(), It.IsAny<CancellationToken>())).ThrowsAsync(_unreachable);

        // Act
        var answer = await _carrier.SendAsync(_join, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(_unreachable.Message, answer.Failure);
        Assert.Equal([_waiting.SessionId, _join.SessionId], answer.Queue?.Waiting.Select(run => run.SessionId));
        Assert.Equal(_join.ToAction(_timeProvider.GetUtcNow()), Assert.Single(Assert.Single(_written).Unsent));
        Assert.True(_carrier.Behind);
    }

    [Fact]
    public async Task Send_ActionsKeptFromBefore_GoFirst()
    {
        // Arrange
        var kept = new RunQueueAction(RunQueueActionKind.HandOver, null, null, null, Generated.NewUtcTimestamp());
        List<RunQueueAction> sent = [];
        Hold(new RunQueueState(RunQueue.Idle, [kept]));
        _api.Setup(api => api.SendAsync(Capture.In(sent), It.IsAny<CancellationToken>())).ReturnsAsync(RunQueue.Idle);

        // Act
        await _carrier.SendAsync(_join, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([kept, _join.ToAction(_timeProvider.GetUtcNow())], sent);
    }

    [Fact]
    public async Task Send_ServerRefusesTheAction_SaysSoAndDropsIt()
    {
        // Arrange
        var refused = new HttpRequestException(Generated.NewMessageText(), null, HttpStatusCode.BadRequest);
        Hold(RunQueueState.Unknown);
        _api.Setup(api => api.SendAsync(It.IsAny<RunQueueAction>(), It.IsAny<CancellationToken>())).ThrowsAsync(refused);

        // Act
        var answer = await _carrier.SendAsync(_join, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(refused.Message, answer.Failure);
        Assert.Empty(Assert.Single(_written).Unsent);
    }

    [Fact]
    public async Task Refresh_AnotherRunIsNowNext_WritesItsTurn()
    {
        // Arrange
        Hold(new RunQueueState(RunQueue.Idle, []));
        Answer(new RunQueue(null, [_waiting]));

        // Act
        await _carrier.RefreshAsync(TestContext.Current.CancellationToken);

        // Assert
        _files.Verify(files => files.WriteTurnAsync(_waiting, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Send_AnotherRunIsNowNext_WritesItsTurn()
    {
        // Arrange
        Hold(new RunQueueState(new RunQueue(null, [_waiting with { SessionId = Generated.NewLettersOnlyToken() }, _waiting]), []));
        Answer(new RunQueue(null, [_waiting]));

        // Act
        await _carrier.SendAsync(RunQueueRequest.List, TestContext.Current.CancellationToken);

        // Assert
        _files.Verify(files => files.WriteTurnAsync(_waiting, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Refresh_SameRunStillNext_WritesNoTurn()
    {
        // Arrange
        Hold(new RunQueueState(new RunQueue(null, [_waiting]), []));
        Answer(new RunQueue(null, [_waiting]));

        // Act
        await _carrier.RefreshAsync(TestContext.Current.CancellationToken);

        // Assert
        _files.Verify(files => files.WriteTurnAsync(It.IsAny<QueuedRun>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Refresh_ARunIsActive_WritesNoTurn()
    {
        // Arrange
        Hold(RunQueueState.Unknown);
        Answer(new RunQueue(new ActiveRun(null, Generated.NewDisplayName(), Generated.NewUtcTimestamp()), [_waiting]));

        // Act
        await _carrier.RefreshAsync(TestContext.Current.CancellationToken);

        // Assert
        _files.Verify(files => files.WriteTurnAsync(It.IsAny<QueuedRun>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Refresh_ServerUnreachable_KeepsNoQuestionToAskAgain()
    {
        // Arrange
        Hold(RunQueueState.Unknown);
        _api.Setup(api => api.SendAsync(It.IsAny<RunQueueAction>(), It.IsAny<CancellationToken>())).ThrowsAsync(_unreachable);

        // Act
        var failure = await _carrier.RefreshAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(_unreachable.Message, failure);
        Assert.Empty(Assert.Single(_written).Unsent);
    }

    public void Dispose() => _carrier.Dispose();

    private void Hold(RunQueueState state) => _files.Setup(files => files.ReadStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(state);

    private void Answer(RunQueue queue) => _api.Setup(api => api.SendAsync(It.IsAny<RunQueueAction>(), It.IsAny<CancellationToken>())).ReturnsAsync(queue);
}
