namespace Sentinel.Tests.Unit.RunQueues;

using Sentinel.RunQueues;

[Trait("Category", "Unit")]
public sealed class QueueOrderTests
{
    private readonly string _first = Generated.NewLettersOnlyToken();
    private readonly string _second = Generated.NewLettersOnlyToken();
    private readonly string _third = Generated.NewLettersOnlyToken();

    [Fact]
    public void After_LastMovedToTheFront_KeepsTheOthersInOrder()
    {
        // Act
        var order = QueueOrder.After([_first, _second, _third], _third, QueueMove.Front);

        // Assert
        Assert.Equal([_third, _first, _second], order);
    }

    [Fact]
    public void After_MovedUp_PassesOne()
    {
        // Act
        var order = QueueOrder.After([_first, _second, _third], _third, QueueMove.Up);

        // Assert
        Assert.Equal([_first, _third, _second], order);
    }

    [Fact]
    public void After_MovedDown_LetsOnePass()
    {
        // Act
        var order = QueueOrder.After([_first, _second, _third], _first, QueueMove.Down);

        // Assert
        Assert.Equal([_second, _first, _third], order);
    }

    [Fact]
    public void After_FirstMovedUp_StaysFirst()
    {
        // Act
        var order = QueueOrder.After([_first, _second], _first, QueueMove.Up);

        // Assert
        Assert.Equal([_first, _second], order);
    }

    [Fact]
    public void After_LastMovedDown_StaysLast()
    {
        // Act
        var order = QueueOrder.After([_first, _second], _second, QueueMove.Down);

        // Assert
        Assert.Equal([_first, _second], order);
    }

    [Fact]
    public void After_SessionNotWaiting_ChangesNothing()
    {
        // Act
        var order = QueueOrder.After([_first, _second], _third, QueueMove.Front);

        // Assert
        Assert.Equal([_first, _second], order);
    }
}
