namespace Sentinel.Tests.Unit.Caretaker;

using Sentinel.Listeners.Caretaker;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class FeedTests
{
    private readonly TextOptions _text = CaretakerFixtures.Text();
    private readonly DateTimeOffset _now = Generated.NewUtcTimestamp();

    [Fact]
    public void Status_NothingWrong_IsHealthy()
    {
        // Act
        var feed = StatusFeed.Of([CaretakerFixtures.Event(EventState.Completed)], false, _text, _now);

        // Assert
        Assert.Equal(FeedHealth.Healthy, feed.Health);
        Assert.Equal(_text.WorkerCheck, Assert.Single(feed.Checks).Name);
    }

    [Fact]
    public void Status_SilentWorker_IsUnhealthy()
    {
        // Act
        var feed = StatusFeed.Of([CaretakerFixtures.Event(EventState.Failed)], true, _text, _now);

        // Assert
        Assert.Equal(FeedHealth.Unhealthy, feed.Health);
    }

    [Fact]
    public void Status_FailedEvent_IsDegradedAndSaysWhy()
    {
        // Arrange
        var failed = CaretakerFixtures.Event(EventState.Failed) with { Failure = Generated.NewMessageText() };

        // Act
        var feed = StatusFeed.Of([failed], false, _text, _now);

        // Assert
        Assert.Equal(FeedHealth.Degraded, feed.Health);
        Assert.Contains(feed.Checks, check => string.Equals(check.Detail, failed.Failure, StringComparison.Ordinal));
    }

    [Fact]
    public void Status_EventPutBackAfterAFailure_IsDegradedAndSaysWhy()
    {
        // Arrange
        var postponed = CaretakerFixtures.Event(EventState.Pending) with { Failure = Generated.NewMessageText() };

        // Act
        var feed = StatusFeed.Of([postponed], false, _text, _now);

        // Assert
        Assert.Equal(FeedHealth.Degraded, feed.Health);
        Assert.Contains(feed.Checks, check => string.Equals(check.Detail, postponed.Failure, StringComparison.Ordinal));
    }

    [Fact]
    public void Status_WaitingEvent_StaysHealthyAndNamesTheQuestion()
    {
        // Arrange
        var question = Generated.NewLettersOnlyToken();
        var waiting = CaretakerFixtures.Event(EventState.Waiting) with { QuestionId = question };

        // Act
        var feed = StatusFeed.Of([waiting], false, _text, _now);

        // Assert
        Assert.Equal(FeedHealth.Healthy, feed.Health);
        Assert.Contains(feed.Checks, check => check.Detail?.Contains(question, StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Replies_OnlyFinishedEventsWithAReply()
    {
        // Arrange
        var replied = CaretakerFixtures.Event(EventState.Completed) with { FinishedAt = Generated.NewUtcTimestamp(), Reply = Generated.NewMessageText() };
        var silent = CaretakerFixtures.Event(EventState.Completed) with { FinishedAt = Generated.NewUtcTimestamp() };

        // Act
        var feed = ReplyFeed.Of([replied, silent, CaretakerFixtures.Event(EventState.Running)], _now);

        // Assert
        Assert.Equal(replied.Reply, Assert.Single(feed.Items).Text);
    }
}
