namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Moq;
using Npgsql;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionCommandTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly string _message = Generated.NewMessageText();

    [Fact]
    public void Start_ChosenMachine_SendsTheOperatorsMessageToIt()
    {
        // Arrange
        var chosen = SessionFixtures.Machine();
        _harness.Sessions.Setup(store => store.MachinesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([SessionFixtures.Machine(), chosen]);
        _harness.Sessions.Setup(store => store.StartAsync(_harness.OperatorId, chosen.Id, _message, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var cut = _harness.Context.Render<StartSession>();

        // Act
        cut.Find("#start-machine").Change(chosen.Id);
        cut.Find("#start-text").Input(_message);
        cut.Find("#start-submit").Click();

        // Assert
        _harness.Sessions.Verify(store => store.StartAsync(_harness.OperatorId, chosen.Id, _message, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(DisplayMapper.CommandSentMessage, cut.Find("#start-message").TextContent);
    }

    [Fact]
    public void Start_CommandCompletes_ShowsTheOutcomeWithoutAReload()
    {
        // Arrange
        var command = SessionFixtures.Command();
        _harness.Sessions.Setup(store => store.MachinesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([SessionFixtures.Machine()]);
        _harness.Sessions.Setup(store => store.CommandsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([command]);
        var cut = _harness.Context.Render<StartSession>();
        var completed = command with { TakenAt = Generated.NewUtcTimestamp(), CompletedAt = Generated.NewUtcTimestamp(), Outcome = CommandOutcome.Failed, Detail = Generated.NewMessageText() };
        _harness.Sessions.Setup(store => store.CommandsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([completed]);

        // Act
        _harness.Changes.Announce(StoreArea.Sessions, command.SessionId);

        // Assert
        cut.WaitForAssertion(() => Assert.Contains(completed.Detail, cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommandRow, command.Id)}").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public void Start_MachineReportsAProblem_ShowsItWithoutAReload()
    {
        // Arrange
        var machine = SessionFixtures.Machine();
        var troubled = machine with { Problems = Generated.NewMessageText() };
        _harness.Sessions.SetupSequence(store => store.MachinesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([machine]).ReturnsAsync([troubled]);
        var cut = _harness.Context.Render<StartSession>();

        // Act
        _harness.Changes.Announce(StoreArea.Machines, machine.Id);

        // Assert
        Assert.Equal(troubled.Problems, cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.MachineProblems, machine.Id)}").TextContent);
    }

    [Theory]
    [InlineData(true, DisplayMapper.CommandCanceledMessage)]
    [InlineData(false, DisplayMapper.CommandNotCanceledMessage)]
    public void Start_CancelingAWaitingCommand_SaysWhetherItWasInTime(bool inTime, string message)
    {
        // Arrange
        var command = SessionFixtures.Command();
        _harness.Sessions.Setup(store => store.MachinesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([SessionFixtures.Machine()]);
        _harness.Sessions.Setup(store => store.CommandsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([command]);
        _harness.Sessions.Setup(store => store.CancelCommandAsync(_harness.OperatorId, command.Id, It.IsAny<CancellationToken>())).ReturnsAsync(inTime);
        var cut = _harness.Context.Render<StartSession>();

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommandCancel, command.Id)}").Click();

        // Assert
        Assert.Equal(message, cut.Find("#start-message").TextContent);
    }

    [Fact]
    public void Cancel_OnTheSessionsPage_CancelsTheCommand()
    {
        // Arrange
        var command = SessionFixtures.Command();
        var session = Known(SessionFixtures.Detail() with { Commands = [command] });
        _harness.Sessions.Setup(store => store.CancelCommandAsync(_harness.OperatorId, command.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render(session);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommandCancel, command.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.CommandCanceledMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void Cancel_CommandTheMachineHasTaken_IsNotOffered()
    {
        // Arrange
        var command = SessionFixtures.Command() with { TakenAt = Generated.NewUtcTimestamp() };
        var session = Known(SessionFixtures.Detail() with { Commands = [command] });

        // Act
        var cut = Render(session);

        // Assert
        Assert.Empty(cut.FindAll($"#{DisplayMapper.ElementId(ElementIds.CommandCancel, command.Id)}"));
    }

    [Fact]
    public void Resume_StoppedSession_SendsTheOperatorsMessage()
    {
        // Arrange
        var session = Known(Stopped());
        _harness.Sessions.Setup(store => store.ResumeAsync(_harness.OperatorId, session.Summary.Id, _message, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render(session);

        // Act
        cut.Find("#resume-text").Input(_message);
        cut.Find("#resume-submit").Click();

        // Assert
        Assert.Equal(DisplayMapper.CommandSentMessage, cut.Find("#session-message").TextContent);
        Assert.Empty(cut.FindAll("#stop-submit"));
        Assert.True(cut.Find("#resume-submit").HasAttribute(AttributeNames.Disabled));
    }

    [Fact]
    public void Start_ClickedTwiceBeforeItIsSaved_StartsOneSession()
    {
        // Arrange
        var machine = SessionFixtures.Machine();
        var saving = new TaskCompletionSource();
        _harness.Sessions.Setup(store => store.MachinesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([machine]);
        _harness.Sessions.Setup(store => store.StartAsync(_harness.OperatorId, machine.Id, _message, It.IsAny<CancellationToken>())).Returns(saving.Task);
        var cut = _harness.Context.Render<StartSession>();
        cut.Find("#start-text").Input(_message);
        var submit = cut.Find("#start-submit");

        // Act
        submit.Click();
        submit.Click();

        // Assert
        _harness.Sessions.Verify(store => store.StartAsync(_harness.OperatorId, machine.Id, _message, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Start_NotSaved_SaysSoAndKeepsTheMessage()
    {
        // Arrange
        var machine = SessionFixtures.Machine();
        _harness.Sessions.Setup(store => store.MachinesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([machine]);
        _harness.Sessions.Setup(store => store.StartAsync(_harness.OperatorId, machine.Id, _message, It.IsAny<CancellationToken>())).ThrowsAsync(new NpgsqlException());
        var cut = _harness.Context.Render<StartSession>();

        // Act
        cut.Find("#start-text").Input(_message);
        cut.Find("#start-submit").Click();

        // Assert
        Assert.Equal(DisplayMapper.NotSavedMessage, cut.Find("#start-message").TextContent);
        Assert.Equal(_message, cut.Find("#start-text").GetAttribute(AttributeNames.Value));
    }

    [Fact]
    public void Resume_NotSaved_SaysSoAndKeepsTheMessage()
    {
        // Arrange
        var session = Known(Stopped());
        _harness.Sessions.Setup(store => store.ResumeAsync(_harness.OperatorId, session.Summary.Id, _message, It.IsAny<CancellationToken>())).ThrowsAsync(new NpgsqlException());
        var cut = Render(session);

        // Act
        cut.Find("#resume-text").Input(_message);
        cut.Find("#resume-submit").Click();

        // Assert
        Assert.Equal(DisplayMapper.NotSavedMessage, cut.Find("#session-message").TextContent);
        Assert.Equal(_message, cut.Find("#resume-text").GetAttribute(AttributeNames.Value));
    }

    [Fact]
    public void Resume_CommandUnderWay_CannotBeSentAgain()
    {
        // Arrange
        var session = Known(Stopped() with { Commands = [SessionFixtures.Command()] });
        var cut = Render(session);

        // Act
        cut.Find("#resume-text").Input(_message);

        // Assert
        Assert.True(cut.Find("#resume-submit").HasAttribute(AttributeNames.Disabled));
    }

    [Fact]
    public void Stop_SessionEndedMeanwhile_SaysNothingWasSent()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail());
        _harness.Sessions.Setup(store => store.StopAsync(_harness.OperatorId, session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var cut = Render(session);

        // Act
        cut.Find("#stop-submit").Click();

        // Assert
        Assert.Equal(DisplayMapper.CommandNotSentMessage, cut.Find("#session-message").TextContent);
        Assert.Empty(cut.FindAll("#resume-submit"));
    }

    public void Dispose() => _harness.Dispose();

    private static SessionDetail Stopped()
    {
        var detail = SessionFixtures.Detail();
        return detail with { Summary = detail.Summary with { StoppedAt = Generated.NewUtcTimestamp() } };
    }

    private SessionDetail Known(SessionDetail session)
    {
        _harness.Sessions.Setup(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        return session;
    }

    private IRenderedComponent<SessionPage> Render(SessionDetail session) =>
        _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, session.Summary.Id));
}
