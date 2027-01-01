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

    [Fact]
    public void Of_ChatAsk_RecordsItApartFromTheOnesAskedOnThePage()
    {
        // Arrange
        var chat = SessionFixtures.Ask() with { Source = AskSource.Chat, Reply = Generated.NewMessageText(), RepliedAt = Generated.NewUtcTimestamp() };

        // Act
        var stored = StoredSession.Of(SessionFixtures.Detail() with { Asks = [chat] });

        // Assert
        Assert.Equal((chat.Id, chat.Reply), (Assert.Single(stored.Record.ChatAsks).Id, Assert.Single(stored.Record.ChatAsks).Reply));
        Assert.Empty(stored.Record.Replies);
        Assert.Empty(stored.Asked);
    }

    [Fact]
    public void Of_GivenAndTakenHandoffs_RecordsOneAsGivenAndTheOtherAsTaken()
    {
        // Arrange
        var detail = SessionFixtures.Detail();
        var given = BoardFixtures.Handoff() with { SessionId = detail.Summary.Id };
        var taken = BoardFixtures.Handoff() with { ToSessionId = detail.Summary.Id, Outcome = Generated.NewMessageText(), TakenAt = Generated.NewUtcTimestamp() };

        // Act
        var stored = StoredSession.Of(detail with { Handoffs = [given, taken] });

        // Assert
        Assert.Equal(given.Id, Assert.Single(stored.Record.Handoffs).Id);
        Assert.Equal((taken.SessionId, taken.Id), (Assert.Single(stored.Record.Taken).FromSessionId, Assert.Single(stored.Record.Taken).Id));
        Assert.Equal([given, taken], stored.Handoffs);
    }

    [Fact]
    public void Of_StoppedSessionWithAPermission_RecordsThePermissionAndNoEnd()
    {
        // Arrange
        var permission = SessionFixtures.Permission();
        var detail = SessionFixtures.Detail();
        var stopped = detail with { Summary = detail.Summary with { StoppedAt = Generated.NewUtcTimestamp() }, Permissions = [permission] };

        // Act
        var stored = StoredSession.Of(stopped);

        // Assert
        Assert.Equal(permission.Id, Assert.Single(stored.Record.Permissions).Id);
        Assert.Null(stored.Record.EndedAt);
    }

    [Fact]
    public void Of_HandoffStillWaiting_RecordsNoReceipt()
    {
        // Arrange
        var detail = SessionFixtures.Detail();
        var waiting = BoardFixtures.Handoff() with { ToSessionId = detail.Summary.Id };

        // Act
        var stored = StoredSession.Of(detail with { Handoffs = [waiting] });

        // Assert
        Assert.Empty(stored.Record.Taken);
        Assert.Empty(stored.Record.Handoffs);
    }
}
