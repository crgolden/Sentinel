namespace Sentinel.Tests.Unit.Sessions;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Npgsql;
using Sentinel.Components;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class OperatorEndpointsTests
{
    private readonly Mock<IOperatorSessionStore> _store = new(MockBehavior.Strict);
    private readonly Guid _operatorId = Generated.NewUserId();
    private readonly SessionQuestion _question = SessionFixtures.Question();
    private readonly string _text = Generated.NewMessageText();
    private readonly ClaimsPrincipal _operator;

    public OperatorEndpointsTests()
    {
        _operator = new ClaimsPrincipal(new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, _operatorId.ToString())]));
    }

    [Fact]
    public async Task Answer_Saved_SaysSoAndForgetsTheUnsentText()
    {
        // Arrange
        Answers().ReturnsAsync(true);

        // Act
        var result = await AnswerAsync(_operator);

        // Assert
        AssertReturns(result, _question.SessionId, OperatorOutcome.AnswerSent, UnsentText.Key(_question.SessionId, _question.Id));
    }

    [Fact]
    public async Task Answer_QuestionClosedMeanwhile_SaysSoAndKeepsTheUnsentText()
    {
        // Arrange
        Answers().ReturnsAsync(false);

        // Act
        var result = await AnswerAsync(_operator);

        // Assert
        AssertReturns(result, _question.SessionId, OperatorOutcome.QuestionClosed, null);
    }

    [Fact]
    public async Task Answer_NotSaved_SaysSoAndKeepsTheUnsentText()
    {
        // Arrange
        Answers().ThrowsAsync(new NpgsqlException());

        // Act
        var result = await AnswerAsync(_operator);

        // Assert
        AssertReturns(result, _question.SessionId, OperatorOutcome.NotSaved, null);
    }

    [Fact]
    public async Task Answer_QuestionOfAnotherSession_IsRefused()
    {
        // Act
        var result = await OperatorEndpoints.AnswerAsync(Generated.NewLettersOnlyToken(), new AnswerForm(ShownContent.Write(_question), _text), _operator, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<BadRequest>(result);
    }

    [Fact]
    public async Task Answer_Blank_IsRefused()
    {
        // Act
        var result = await OperatorEndpoints.AnswerAsync(_question.SessionId, new AnswerForm(ShownContent.Write(_question), Generated.NewBlankRun()), _operator, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<BadRequest>(result);
    }

    [Fact]
    public async Task Answer_UnreadableQuestion_IsRefused()
    {
        // Act
        var result = await OperatorEndpoints.AnswerAsync(_question.SessionId, new AnswerForm(Generated.NewLettersOnlyToken(), _text), _operator, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<BadRequest>(result);
    }

    [Fact]
    public async Task Ask_Blank_IsRefused()
    {
        // Act
        var result = await OperatorEndpoints.AskAsync(_question.SessionId, new AskForm(Generated.NewUserId(), Generated.NewBlankRun()), _operator, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<BadRequest>(result);
    }

    [Fact]
    public async Task Marks_UnreadableMessage_AreRefused()
    {
        // Arrange
        var form = new CommitMarkForm(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken());

        // Act
        var marked = await OperatorEndpoints.MarkAsync(_question.SessionId, form, _operator, _store.Object, TestContext.Current.CancellationToken);
        var takenBack = await OperatorEndpoints.TakeBackAsync(_question.SessionId, form, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<BadRequest>(marked);
        Assert.IsType<BadRequest>(takenBack);
    }

    [Fact]
    public async Task Marks_MessageChangedMeanwhile_SaySo()
    {
        // Arrange
        var form = new CommitMarkForm(Generated.NewLettersOnlyToken(), ShownContent.Write(_text));
        _store.Setup(store => store.MarkCommittedAsync(_operatorId, _question.SessionId, form.CommitMessageId, _text, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _store.Setup(store => store.TakeBackMarkAsync(_question.SessionId, form.CommitMessageId, _text, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var marked = await OperatorEndpoints.MarkAsync(_question.SessionId, form, _operator, _store.Object, TestContext.Current.CancellationToken);
        var takenBack = await OperatorEndpoints.TakeBackAsync(_question.SessionId, form, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        AssertReturns(marked, _question.SessionId, OperatorOutcome.CommitChanged, null);
        AssertReturns(takenBack, _question.SessionId, OperatorOutcome.CommitChanged, null);
    }

    [Fact]
    public async Task Writes_WithoutAnOperatorId_AreForbidden()
    {
        // Arrange
        var nobody = new ClaimsPrincipal(new ClaimsIdentity());

        // Act
        var answered = await AnswerAsync(nobody);
        var asked = await OperatorEndpoints.AskAsync(_question.SessionId, new AskForm(Generated.NewUserId(), _text), nobody, _store.Object, TestContext.Current.CancellationToken);
        var marked = await OperatorEndpoints.MarkAsync(_question.SessionId, new CommitMarkForm(Generated.NewLettersOnlyToken(), ShownContent.Write(_text)), nobody, _store.Object, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ForbidHttpResult>(answered);
        Assert.IsType<ForbidHttpResult>(asked);
        Assert.IsType<ForbidHttpResult>(marked);
    }

    [Fact]
    public void Outcomes_EachHaveAMessage()
    {
        // Act
        var messages = Enum.GetNames<OperatorOutcome>().Select(DisplayMapper.Message);

        // Assert
        Assert.All(messages, Assert.NotNull);
    }

    [Fact]
    public void Outcome_Unknown_HasNoMessage()
    {
        // Act
        var message = DisplayMapper.Message(Generated.NewLettersOnlyToken());

        // Assert
        Assert.Null(message);
    }

    private static void AssertReturns(IResult result, string sessionId, OperatorOutcome outcome, string? sentKey)
    {
        var redirect = Assert.IsType<RedirectHttpResult>(result);
        Assert.Equal($"{EndpointRoutes.Root}{PageRoutes.SessionAfter(sessionId, outcome, sentKey)}", redirect.Url);
    }

    private Moq.Language.Flow.ISetup<IOperatorSessionStore, Task<bool>> Answers() =>
        _store.Setup(store => store.AnswerAsync(_operatorId, It.Is<SessionQuestion>(question => question.Id == _question.Id && question.Question == _question.Question), _text, It.IsAny<CancellationToken>()));

    private Task<IResult> AnswerAsync(ClaimsPrincipal user) =>
        OperatorEndpoints.AnswerAsync(_question.SessionId, new AnswerForm(ShownContent.Write(_question), _text), user, _store.Object, TestContext.Current.CancellationToken);
}
