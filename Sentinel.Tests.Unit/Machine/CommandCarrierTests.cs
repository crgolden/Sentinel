namespace Sentinel.Tests.Unit.Machine;

using Moq;
using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class CommandCarrierTests : IDisposable
{
    private readonly Mock<ICommandApi> _api = new(MockBehavior.Strict);
    private readonly Mock<ICommandProgram> _program = new(MockBehavior.Strict);
    private readonly TakenCommand _command = new(Generated.NewUserId(), Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewMessageText(), false);
    private readonly CommandReport _report = new(CommandOutcome.Done, Generated.NewMessageText());
    private readonly CommandCarrier _carrier;

    public CommandCarrierTests()
    {
        _api.Setup(api => api.ReportAsync(It.IsAny<Guid>(), It.IsAny<CommandReport>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _program.Setup(program => program.RunAsync(_command, It.IsAny<CancellationToken>())).ReturnsAsync(_report);
        _carrier = new CommandCarrier(_api.Object, _program.Object);
    }

    [Fact]
    public async Task CarryOut_Command_ReportsWhatTheProgramAnswered()
    {
        // Arrange
        Waiting(_command);

        // Act
        await _carrier.CarryOutAsync(TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.ReportAsync(_command.Id, _report, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Null(_carrier.Failure);
    }

    [Fact]
    public async Task CarryOut_InterruptedCommand_IsReportedAndNeverRunAgain()
    {
        // Arrange
        Waiting(_command with { Interrupted = true });

        // Act
        await _carrier.CarryOutAsync(TestContext.Current.CancellationToken);

        // Assert
        _program.VerifyNoOtherCalls();
        _api.Verify(api => api.ReportAsync(_command.Id, new CommandReport(CommandOutcome.Failed, CommandCarrier.Interrupted), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CarryOut_ProgramFails_ReportsTheReason()
    {
        // Arrange
        var failure = new InvalidOperationException(Generated.NewMessageText());
        Waiting(_command);
        _program.Setup(program => program.RunAsync(_command, It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        await _carrier.CarryOutAsync(TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.ReportAsync(_command.Id, new CommandReport(CommandOutcome.Failed, failure.Message), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CarryOut_ReportWasLost_IsSentAgainWithoutRunningTheCommandAgain()
    {
        // Arrange
        List<CommandReport> reports = [];
        Waiting(_command);
        _api.SetupSequence(api => api.ReportAsync(_command.Id, Capture.In(reports), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException(Generated.NewMessageText()))
            .Returns(Task.CompletedTask);
        await _carrier.CarryOutAsync(TestContext.Current.CancellationToken);

        // Act
        await _carrier.CarryOutAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([_report, _report], reports);
        _program.Verify(program => program.RunAsync(_command, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Null(_carrier.Failure);
    }

    [Fact]
    public async Task CarryOut_SentinelUnreachable_KeepsTheReason()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        _api.Setup(api => api.TakeAsync(It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        await _carrier.CarryOutAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(failure.Message, _carrier.Failure);
    }

    public void Dispose() => _carrier.Dispose();

    private void Waiting(TakenCommand command) =>
        _api.SetupSequence(api => api.TakeAsync(It.IsAny<CancellationToken>())).ReturnsAsync(command).ReturnsAsync((TakenCommand?)null);
}
