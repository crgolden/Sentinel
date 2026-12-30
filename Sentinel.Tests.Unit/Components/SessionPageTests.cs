namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Moq;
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
        _harness.Sessions.Setup(store => store.AnswerAsync(_harness.OperatorId, session.Summary.Id, question.Id, option, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(DisplayMapper.ElementId(ElementIds.QuestionOption, question.Id), 0)}").Click();
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionSubmit, question.Id)}").Click();

        // Assert
        _harness.Sessions.Verify(store => store.AnswerAsync(_harness.OperatorId, session.Summary.Id, question.Id, option, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(DisplayMapper.AnswerSentMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void SessionPage_AnsweringAClosedQuestion_SaysNothingWasSent()
    {
        // Arrange
        var question = SessionFixtures.Question();
        var session = Known(SessionFixtures.Detail(question));
        var answer = Generated.NewMessageText();
        _harness.Sessions.Setup(store => store.AnswerAsync(_harness.OperatorId, session.Summary.Id, question.Id, answer, It.IsAny<CancellationToken>())).ReturnsAsync(false);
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
        _harness.Sessions.Setup(store => store.AskAsync(_harness.OperatorId, session.Summary.Id, ask, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var cut = Render(session.Summary.Id);

        // Act
        cut.Find("#ask-text").Input(ask);
        cut.Find("#ask-submit").Click();

        // Assert
        _harness.Sessions.Verify(store => store.AskAsync(_harness.OperatorId, session.Summary.Id, ask, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(cut.Find("#ask-submit").HasAttribute(AttributeNames.Disabled));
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
