namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Moq;
using Npgsql;
using Sentinel.Components;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionPageTests : IDisposable
{
    private readonly ComponentHarness _harness = new();

    [Fact]
    public void SessionsPage_NoSessions_SaysSo()
    {
        // Arrange
        _harness.Sessions.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var cut = _harness.Context.Render<SessionsPage>();

        // Assert
        Assert.NotNull(cut.Find("#sessions-empty"));
    }

    [Fact]
    public void SessionsPage_Sessions_LinksToEach()
    {
        // Arrange
        var summary = SessionFixtures.Summary();
        _harness.Sessions.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([summary]);

        // Act
        var cut = _harness.Context.Render<SessionsPage>();

        // Assert
        var link = cut.Find($"#{DisplayMapper.ElementId(ElementIds.SessionLink, summary.Id)}");
        Assert.Equal(summary.Goal, link.TextContent);
        Assert.Equal(PageRoutes.Session(summary.Id), link.GetAttribute(AttributeNames.Href));
    }

    [Fact]
    public void SessionPage_UnknownSession_SaysSo()
    {
        // Arrange
        var sessionId = Generated.NewLettersOnlyToken();
        _harness.Sessions.Setup(store => store.FindAsync(sessionId, It.IsAny<CancellationToken>())).ReturnsAsync((SessionDetail?)null);

        // Act
        var cut = Render(sessionId);

        // Assert
        Assert.NotNull(cut.Find("#session-missing"));
    }

    [Fact]
    public void SessionPage_NoOpenQuestion_SaysSoAndShowsTheClosedOnes()
    {
        // Arrange
        var answered = SessionFixtures.Question() with { Answer = Generated.NewMessageText(), AnsweredAt = Generated.NewUtcTimestamp() };
        var withdrawn = SessionFixtures.Question() with { WithdrawnReason = Generated.NewMessageText(), WithdrawnAt = Generated.NewUtcTimestamp() };
        var session = Known(SessionFixtures.Detail(answered, withdrawn));

        // Act
        var cut = Render(session.Summary.Id);

        // Assert
        Assert.NotNull(cut.Find("#questions-empty"));
        Assert.Contains(answered.Answer, cut.Find($"#{DisplayMapper.ElementId(ElementIds.Question, answered.Id)}").TextContent, StringComparison.Ordinal);
        Assert.Contains(withdrawn.WithdrawnReason, cut.Find($"#{DisplayMapper.ElementId(ElementIds.Question, withdrawn.Id)}").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void SessionPage_ChoosingAnOption_SendsItAsTheOperatorsAnswer()
    {
        // Arrange
        var question = SessionFixtures.Question();
        var session = Known(SessionFixtures.Detail(question));
        var option = question.Options.Single();
        _harness.Sessions.Setup(store => store.AnswerAsync(_harness.OperatorId, question, option, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(DisplayMapper.ElementId(ElementIds.QuestionOption, question.Id), 0)}").Click();

        // Assert
        _harness.Sessions.Verify(store => store.AnswerAsync(_harness.OperatorId, question, option, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(DisplayMapper.AnswerSentMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void SessionPage_Options_OnlyTheFirstStandsOut()
    {
        // Arrange
        var question = SessionFixtures.Question() with { Options = [Generated.NewMessageText(), Generated.NewMessageText()] };
        var session = Known(SessionFixtures.Detail(question));
        var options = DisplayMapper.ElementId(ElementIds.QuestionOption, question.Id);

        // Act
        var cut = Render(session.Summary.Id);

        // Assert
        Assert.Equal(Styles.Primary, cut.Find($"#{DisplayMapper.ElementId(options, 0)}").ClassName);
        Assert.False(cut.Find($"#{DisplayMapper.ElementId(options, 1)}").HasAttribute(AttributeNames.Class));
    }

    [Fact]
    public void SessionPage_AnsweringAClosedQuestion_SaysNothingWasSent()
    {
        // Arrange
        var question = SessionFixtures.Question();
        var session = Known(SessionFixtures.Detail(question));
        var answer = Generated.NewMessageText();
        _harness.Sessions.Setup(store => store.AnswerAsync(_harness.OperatorId, question, answer, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionAnswer, question.Id)}").Input(answer);
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionSubmit, question.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.QuestionClosedMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void SessionPage_Asking_SendsTheQuestionAndClearsTheBox()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail());
        var ask = Generated.NewMessageText();
        _harness.Sessions.Setup(store => store.AskAsync(_harness.OperatorId, session.Summary.Id, It.IsAny<Guid>(), ask, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find("#ask-text").Input(ask);
        cut.Find("#ask-submit").Click();

        // Assert
        _harness.Sessions.Verify(store => store.AskAsync(_harness.OperatorId, session.Summary.Id, It.IsAny<Guid>(), ask, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(cut.Find("#ask-submit").HasAttribute(AttributeNames.Disabled));
        Assert.Equal(DisplayMapper.AskSentMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void SessionPage_AskingTwiceBeforeItIsSaved_SendsOnce()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail());
        var ask = Generated.NewMessageText();
        var saving = new TaskCompletionSource();
        _harness.Sessions.Setup(store => store.AskAsync(_harness.OperatorId, session.Summary.Id, It.IsAny<Guid>(), ask, It.IsAny<CancellationToken>())).Returns(saving.Task);
        var cut = Render(session.Summary.Id);
        cut.Find("#ask-text").Input(ask);
        var submit = cut.Find("#ask-submit");

        // Act
        submit.Click();
        submit.Click();

        // Assert
        _harness.Sessions.Verify(store => store.AskAsync(_harness.OperatorId, session.Summary.Id, It.IsAny<Guid>(), ask, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void SessionPage_AskNotSaved_SaysSoAndKeepsTheText()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail());
        var ask = Generated.NewMessageText();
        _harness.Sessions.Setup(store => store.AskAsync(_harness.OperatorId, session.Summary.Id, It.IsAny<Guid>(), ask, It.IsAny<CancellationToken>())).ThrowsAsync(new NpgsqlException());
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find("#ask-text").Input(ask);
        cut.Find("#ask-submit").Click();

        // Assert
        Assert.Equal(DisplayMapper.NotSavedMessage, cut.Find("#session-message").TextContent);
        Assert.Equal(ask, cut.Find("#ask-text").GetAttribute(AttributeNames.Value));
    }

    [Fact]
    public void SessionPage_AnswerNotSaved_SaysSoAndKeepsTheQuestionOpen()
    {
        // Arrange
        var question = SessionFixtures.Question();
        var session = Known(SessionFixtures.Detail(question));
        var answer = Generated.NewMessageText();
        _harness.Sessions.Setup(store => store.AnswerAsync(_harness.OperatorId, question, answer, It.IsAny<CancellationToken>())).ThrowsAsync(new NpgsqlException());
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionAnswer, question.Id)}").Input(answer);
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionSubmit, question.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.NotSavedMessage, cut.Find("#session-message").TextContent);
        Assert.Equal(answer, cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionAnswer, question.Id)}").GetAttribute(AttributeNames.Value));
        Assert.False(cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionSubmit, question.Id)}").HasAttribute(AttributeNames.Disabled));
    }

    [Fact]
    public void SessionPage_AllowingARequest_SendsTheOperatorsDecision()
    {
        // Arrange
        var permission = SessionFixtures.Permission();
        var session = Known(SessionFixtures.Detail() with { Permissions = [permission] });
        _harness.Sessions.Setup(store => store.DecideAsync(_harness.OperatorId, permission, PermissionDecision.Allow, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.PermissionAllow, permission.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.PermissionDecidedMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void SessionPage_DenyingAClosedRequest_SaysNothingWasSent()
    {
        // Arrange
        var permission = SessionFixtures.Permission();
        var session = Known(SessionFixtures.Detail() with { Permissions = [permission] });
        _harness.Sessions.Setup(store => store.DecideAsync(_harness.OperatorId, permission, PermissionDecision.Deny, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.PermissionDeny, permission.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.PermissionClosedMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void SessionPage_StoppedSession_OffersNoDecision()
    {
        // Arrange
        var permission = SessionFixtures.Permission();
        var detail = SessionFixtures.Detail();
        var session = Known(detail with { Summary = detail.Summary with { StoppedAt = Generated.NewUtcTimestamp() }, Permissions = [permission] });

        // Act
        var cut = Render(session.Summary.Id);

        // Assert
        Assert.Empty(cut.FindAll($"#{DisplayMapper.ElementId(ElementIds.Permission, permission.Id)}"));
        Assert.Contains(DisplayMapper.Timestamp(session.Summary.StoppedAt), cut.Find("#session-summary").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void SessionPage_SessionChanges_ShowsTheNewStepWithoutAReload()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail());
        var cut = Render(session.Summary.Id);
        var step = new TimelineEntry(Generated.NewUtcTimestamp(), TimelineKind.Tool, Generated.NewMessageText());
        Known(session with { Timeline = [step] });

        // Act
        _harness.Changes.Announce(StoreArea.Sessions, session.Summary.Id);

        // Assert
        cut.WaitForAssertion(() => Assert.Contains(step.Text, cut.Find("#session-timeline").TextContent, StringComparison.Ordinal));
    }

    public void Dispose() => _harness.Dispose();

    private SessionDetail Known(SessionDetail session)
    {
        _harness.Sessions.Setup(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        return session;
    }

    private IRenderedComponent<SessionPage> Render(string sessionId) =>
        _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, sessionId));
}
