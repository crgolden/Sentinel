namespace Sentinel.Tests.Unit.Components;

using Bunit;
using Moq;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.RunQueues;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class RunQueuePageTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly QueuedRun _waiting = new(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewUtcTimestamp(), null);

    [Fact]
    public void RunQueuePage_NoQueue_SaysSo()
    {
        // Arrange
        _harness.RunQueues.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var cut = _harness.Context.Render<RunQueuePage>();

        // Assert
        Assert.NotNull(cut.Find("#run-queue-empty"));
    }

    [Fact]
    public void RunQueuePage_ActiveRun_NamesItsRepository()
    {
        // Arrange
        var active = new ActiveRun(null, Generated.NewDisplayName(), Generated.NewUtcTimestamp());
        var queue = Known(active);

        // Act
        var cut = _harness.Context.Render<RunQueuePage>();

        // Assert
        Assert.Contains(active.Repository, cut.Find($"#{DisplayMapper.ElementId(ElementIds.ActiveRun, queue.MachineId)}").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ElementIds.QueueFront, QueueMove.Front)]
    [InlineData(ElementIds.QueueUp, QueueMove.Up)]
    [InlineData(ElementIds.QueueDown, QueueMove.Down)]
    public void RunQueuePage_MoveClicked_MovesThatRun(string button, QueueMove move)
    {
        // Arrange
        var queue = Known(null);
        _harness.RunQueues.Setup(store => store.MoveAsync(queue.MachineId, _waiting.SessionId, move, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var cut = _harness.Context.Render<RunQueuePage>();

        // Act
        cut.Find($"#{DisplayMapper.ElementId(button, _waiting.SessionId)}").Click();

        // Assert
        _harness.RunQueues.Verify(store => store.MoveAsync(queue.MachineId, _waiting.SessionId, move, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void RunQueuePage_RemoveClicked_RemovesThatRun()
    {
        // Arrange
        var queue = Known(null);
        _harness.RunQueues.Setup(store => store.RemoveAsync(queue.MachineId, _waiting.SessionId, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var cut = _harness.Context.Render<RunQueuePage>();

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.QueueRemove, _waiting.SessionId)}").Click();

        // Assert
        _harness.RunQueues.Verify(store => store.RemoveAsync(queue.MachineId, _waiting.SessionId, It.IsAny<CancellationToken>()), Times.Once);
    }

    public void Dispose() => _harness.Dispose();

    private RunQueue Known(ActiveRun? active)
    {
        var queue = new RunQueue(Generated.NewLettersOnlyToken(), active, [_waiting]);
        _harness.RunQueues.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([queue]);
        return queue;
    }
}
