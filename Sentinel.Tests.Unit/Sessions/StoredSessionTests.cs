namespace Sentinel.Tests.Unit.Sessions;

using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class StoredSessionTests
{
    [Fact]
    public void Of_AnsweredAndOpenQuestions_RecordsBothAndReturnsOnlyTheAnswer()
    {
        // Arrange
        var open = SessionFixtures.Question();
        var answered = SessionFixtures.Question() with { Answer = Generated.NewMessageText(), AnsweredAt = Generated.NewUtcTimestamp() };

        // Act
        var stored = StoredSession.Of(SessionFixtures.Detail(open, answered));

        // Assert
        Assert.Equal([open.Id, answered.Id], stored.Record.Questions.Select(question => question.Id));
        Assert.Equal([answered], stored.Answered);
    }

    [Fact]
    public void Of_RepliedAsk_RecordsItsReply()
    {
        // Arrange
        var detail = SessionFixtures.Detail();
        var waiting = Assert.Single(detail.Asks);
        var replied = waiting with { Id = Generated.NewUserId(), Reply = Generated.NewMessageText(), RepliedAt = Generated.NewUtcTimestamp() };

        // Act
        var stored = StoredSession.Of(detail with { Asks = [waiting, replied] });

        // Assert
        Assert.Equal(replied.Id, Assert.Single(stored.Record.Replies).Id);
        Assert.Equal([waiting, replied], stored.Asked);
    }
}
