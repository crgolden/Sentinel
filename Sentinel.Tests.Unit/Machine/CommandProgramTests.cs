namespace Sentinel.Tests.Unit.Machine;

using System.Text.Json;
using Microsoft.Extensions.Options;
using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class CommandProgramTests
{
    private readonly string _detail = Generated.NewMessageText();

    [Fact]
    public async Task Run_NoProgramConfigured_IsRefused()
    {
        // Arrange
        var program = new CommandProgram(Options.Create(new SessionCommandOptions(Generated.NewCount())), TimeProvider.System);
        var command = new TakenCommand(Generated.NewUserId(), Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), null, false);

        // Act
        var report = await program.RunAsync(command, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new CommandReport(CommandOutcome.Refused, CommandProgram.NotConfigured), report);
    }

    [Fact]
    public void Report_LowercaseOutcome_IsRead()
    {
        // Arrange
        var output = JsonSerializer.Serialize(new { outcome = JsonNamingPolicy.CamelCase.ConvertName(nameof(CommandOutcome.Refused)), detail = _detail });

        // Act
        var report = CommandProgram.Report(output);

        // Assert
        Assert.Equal(new CommandReport(CommandOutcome.Refused, _detail), report);
    }

    [Fact]
    public void Report_DetailTheDatabaseCannotStore_IsMadeStorable()
    {
        // Arrange
        var output = JsonSerializer.Serialize(new { outcome = JsonNamingPolicy.CamelCase.ConvertName(nameof(CommandOutcome.Done)), detail = $"{_detail}{CommandProgram.Unstorable}" });

        // Act
        var report = CommandProgram.Report(output);

        // Assert
        Assert.Equal($"{_detail}{CommandProgram.Blank}", report.Detail);
    }
}
