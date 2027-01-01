namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Microsoft.JSInterop;
using Moq;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class UnsentTextTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly SessionQuestion _question = SessionFixtures.Question();
    private readonly SessionDetail _session;
    private readonly string _answerBox;

    public UnsentTextTests()
    {
        _session = SessionFixtures.Detail(_question);
        _answerBox = $"#{DisplayMapper.ElementId(ElementIds.QuestionAnswer, _question.Id)}";
        _harness.Sessions.Setup(store => store.FindAsync(_session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_session);
    }

    [Fact]
    public void Answer_TypedThenReloaded_IsStillThere()
    {
        // Arrange
        var answer = Generated.NewMessageText();
        Render().Find(_answerBox).Input(answer);
        _harness.BrowserHolds(_harness.LastStored());

        // Act
        var reloaded = Render();

        // Assert
        Assert.Equal(answer, reloaded.Find(_answerBox).GetAttribute(AttributeNames.Value));
    }

    [Fact]
    public void Answer_TypedBeforeThePageWasLive_IsTakenOver()
    {
        // Arrange
        var answer = Generated.NewMessageText();
        _harness.TabHolds(answer);

        // Act
        var cut = Render();

        // Assert
        Assert.Equal(answer, cut.Find(_answerBox).GetAttribute(AttributeNames.Value));
    }

    [Fact]
    public void Answer_Cleared_IsForgottenInBothPlaces()
    {
        // Arrange
        var cut = Render();
        cut.Find(_answerBox).Input(Generated.NewMessageText());

        // Act
        cut.Find(_answerBox).Input(Generated.NewBlankRun());

        // Assert
        Assert.Single(_harness.Context.JSInterop.Invocations[BrowserStorageConstants.RemoveItem]);
        Assert.Single(_harness.Context.JSInterop.Invocations[BrowserFunctions.ForgetTyped]);
    }

    [Fact]
    public void Reason_TypedOnAnApproval_IsKept()
    {
        // Arrange
        var approval = ApprovalFixtures.Pending();
        var cut = _harness.Context.Render<ApprovalCard>(parameters => parameters.Add(p => p.Approval, approval).Add(p => p.OnDecided, _ => { }));

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.ApprovalReason, approval.Id)}").Input(Generated.NewMessageText());

        // Assert
        Assert.NotNull(_harness.LastStored());
    }

    [Fact]
    public void Answer_Typed_IsNotStoredAsPlainText()
    {
        // Arrange
        var answer = Generated.NewMessageText();
        var cut = Render();

        // Act
        cut.Find(_answerBox).Input(answer);

        // Assert
        Assert.DoesNotContain(answer, _harness.LastStored(), StringComparison.Ordinal);
    }

    [Fact]
    public void Answer_Sent_IsForgotten()
    {
        // Arrange
        var option = _question.Options.Single();
        _harness.Sessions.Setup(store => store.AnswerAsync(_harness.OperatorId, _question, option, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render();

        // Act
        cut.Find($"#{DisplayMapper.ElementId(DisplayMapper.ElementId(ElementIds.QuestionOption, _question.Id), 0)}").Click();

        // Assert
        Assert.Single(_harness.Context.JSInterop.Invocations[BrowserStorageConstants.RemoveItem]);
    }

    [Fact]
    public void Answer_StoredUnderAKeyThatIsGone_IsLeftOut()
    {
        // Arrange
        _harness.BrowserHolds(Generated.NewLettersOnlyToken());

        // Act
        var cut = Render();

        // Assert
        Assert.Null(cut.Find(_answerBox).GetAttribute(AttributeNames.Value));
    }

    [Fact]
    public void Ask_BrowserRefusesToStore_CanStillBeSent()
    {
        // Arrange
        var ask = Generated.NewMessageText();
        _harness.Context.JSInterop.SetupVoid(BrowserStorageConstants.SetItem, _ => true).SetException(new JSException(Generated.NewMessageText()));
        var cut = Render();

        // Act
        cut.Find("#ask-text").Input(ask);

        // Assert
        Assert.False(cut.Find("#ask-submit").HasAttribute(AttributeNames.Disabled));
    }

    public void Dispose() => _harness.Dispose();

    private IRenderedComponent<SessionPage> Render() =>
        _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, _session.Summary.Id));
}
