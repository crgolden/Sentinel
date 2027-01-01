namespace Sentinel.Tests.Unit.Machine;

using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class RunQueueTests
{
    private readonly DateTimeOffset _at = Generated.NewUtcTimestamp();
    private readonly string _repository = Generated.NewDisplayName();
    private readonly QueuedRun _first;
    private readonly QueuedRun _second = new(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewUtcTimestamp(), null);
    private readonly RunQueue _queue;

    public RunQueueTests()
    {
        _first = new QueuedRun(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewUtcTimestamp(), _at);
        _queue = new RunQueue(null, [_first, _second]);
    }

    [Fact]
    public void After_JoinOnAnEmptyQueue_IsFirstFromThatMoment()
    {
        // Act
        var queue = RunQueue.Idle.After(Action(RunQueueActionKind.Join, _second.SessionId));

        // Assert
        Assert.Equal(new QueuedRun(_second.SessionId, _repository, _at, _at), Assert.Single(queue.Waiting));
    }

    [Fact]
    public void After_JoinAgain_KeepsThePlace()
    {
        // Act
        var queue = _queue.After(Action(RunQueueActionKind.Join, _first.SessionId));

        // Assert
        Assert.Equal([_first with { Repository = _repository }, _second], queue.Waiting);
    }

    [Fact]
    public void After_FirstLeaves_TheNextIsFirstFromThatMoment()
    {
        // Act
        var queue = _queue.After(Action(RunQueueActionKind.Leave, _first.SessionId));

        // Assert
        Assert.Equal(_second with { HeadSince = _at }, Assert.Single(queue.Waiting));
    }

    [Fact]
    public void After_ExpiryOfTheCurrentFirst_RemovesIt()
    {
        // Act
        var queue = _queue.After(Action(RunQueueActionKind.Expire, _first.SessionId) with { HeadSince = _first.HeadSince });

        // Assert
        Assert.Equal(_second.SessionId, Assert.Single(queue.Waiting).SessionId);
    }

    [Fact]
    public void After_ExpiryNamingAnotherTime_ChangesNothing()
    {
        // Act
        var queue = _queue.After(Action(RunQueueActionKind.Expire, _first.SessionId) with { HeadSince = Generated.NewUtcTimestamp() });

        // Assert
        Assert.Equal(_queue.Waiting, queue.Waiting);
    }

    [Fact]
    public void After_FirstStarts_IsActiveAndNobodyIsNext()
    {
        // Act
        var queue = _queue.After(Action(RunQueueActionKind.Start, _first.SessionId));

        // Assert
        Assert.Equal(new ActiveRun(_first.SessionId, _repository, _at), queue.Active);
        Assert.Equal([_second], queue.Waiting);
        Assert.Null(queue.Next);
    }

    [Fact]
    public void After_HandOver_TheFirstIsNext()
    {
        // Arrange
        var running = new RunQueue(new ActiveRun(null, _repository, _at), [_second]);

        // Act
        var queue = running.After(Action(RunQueueActionKind.HandOver, null));

        // Assert
        Assert.Null(queue.Active);
        Assert.Equal(_second with { HeadSince = _at }, queue.Next);
    }

    private RunQueueAction Action(RunQueueActionKind kind, string? sessionId) => new(kind, sessionId, _repository, null, _at);
}
