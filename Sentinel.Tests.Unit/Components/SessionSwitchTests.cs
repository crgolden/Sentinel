namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Sentinel.Components;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionSwitchTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly SessionQuestion _question = SessionFixtures.Question();
    private readonly SessionDetail _session;

    public SessionSwitchTests()
    {
        _session = SessionFixtures.Detail(_question);
        _harness.Sessions.Setup(store => store.FindAsync(_session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_session);
    }

    [Fact]
    public void BeforeThePageIsLive_AnswersAsksAndMarksCanBeSent()
    {
        // Arrange
        NotLive();

        // Act
        var cut = Render();

        // Assert
        Assert.All(
            [
                cut.Find($"#{DisplayMapper.ElementId(DisplayMapper.ElementId(ElementIds.QuestionOption, _question.Id), 0)}"),
                cut.Find($"#{DisplayMapper.ElementId(ElementIds.QuestionSubmit, _question.Id)}"),
                cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitMark, _session.CommitMessages[0].Id)}"),
                cut.Find("#ask-submit"),
            ],
            button => Assert.False(button.HasAttribute(AttributeNames.Disabled)));
    }

    [Fact]
    public void BeforeThePageIsLive_TheSessionIsKeptForTheLivePage()
    {
        // Arrange
        NotLive();

        // Act
        var cut = Render();

        // Assert
        Assert.Same(_session, _harness.Carried.Take(cut.Instance.CarriedAs));
    }

    [Fact]
    public void Live_WithACarriedSession_ShowsItBeforeTheStoreAnswers()
    {
        // Arrange
        _harness.Sessions.Setup(store => store.FindAsync(_session.Summary.Id, It.IsAny<CancellationToken>())).Returns(new TaskCompletionSource<SessionDetail?>().Task);
        _harness.Context.ComponentFactories.Add(new SessionPage { Changes = _harness.Changes, CarriedAs = _harness.Carried.Keep(_session) });

        // Act
        var cut = Render();

        // Assert
        Assert.Contains(_question.Question, cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Asking_KeepsTheIdThePageWasFirstShownWith()
    {
        // Arrange
        var askId = Generated.NewUserId();
        var ask = Generated.NewMessageText();
        _harness.Sessions.Setup(store => store.AskAsync(_harness.OperatorId, _session.Summary.Id, askId, ask, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _harness.Context.ComponentFactories.Add(new SessionPage { Changes = _harness.Changes, AskId = askId });
        var cut = Render();

        // Act
        cut.Find("#ask-text").Input(ask);
        cut.Find("#ask-submit").Click();

        // Assert
        Assert.Equal(DisplayMapper.AskSentMessage, cut.Find("#session-message").TextContent);
        Assert.NotEqual(askId, cut.Instance.AskId);
    }

    [Fact]
    public void ReturnedFromAForm_SaysHowItWentAndLeavesTheCleanAddress()
    {
        // Arrange
        var navigation = _harness.Context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(PageRoutes.SessionAfter(_session.Summary.Id, OperatorOutcome.AnswerSent, null));

        // Act
        var cut = Render();

        // Assert
        Assert.Equal(DisplayMapper.AnswerSentMessage, cut.Find("#session-message").TextContent);
        Assert.Equal(navigation.ToAbsoluteUri(PageRoutes.Session(_session.Summary.Id)).AbsoluteUri, navigation.Uri);
    }

    public void Dispose() => _harness.Dispose();

    private void NotLive() => _harness.Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), false));

    private IRenderedComponent<SessionPage> Render() =>
        _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, _session.Summary.Id));
}
