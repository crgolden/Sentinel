namespace Sentinel.Tests.Integration;

using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Sentinel.Machine;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class SessionCommandApiTests(SentinelWebApplicationFactory factory) : IAsyncLifetime
{
    private readonly string _sessionId = Generated.NewUserId().ToString();
    private readonly string _message = Generated.NewMessageText();
    private readonly CommandApi _first = new(new MachineClients(factory, factory.FirstMachine));
    private readonly CommandApi _second = new(new MachineClients(factory, factory.SecondMachine));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IOperatorSessionStore Operator => factory.Services.GetRequiredService<IOperatorSessionStore>();

    private IMachineSessionStore Machines => factory.Services.GetRequiredService<IMachineSessionStore>();

    public async ValueTask InitializeAsync()
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(IntegrationConstants.ClearCommands);
        await command.ExecuteNonQueryAsync(Token);
        await Machines.UploadAsync(factory.FirstMachine, _sessionId, SessionUploads.Empty(), Token);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Take_StartedByTheOperator_GoesOnlyToTheChosenMachine()
    {
        await Operator.StartAsync(Generated.NewUserId(), factory.FirstMachine, _message, Token);

        var elsewhere = await _second.TakeAsync(Token);
        var taken = await _first.TakeAsync(Token);

        Assert.Null(elsewhere);
        Assert.Equal((SessionUploads.JsonName(nameof(CommandAction.Start)), _message, false), (taken?.Action, taken?.Message, taken?.Interrupted));
    }

    [Fact]
    public async Task Take_CommandTakenBefore_SaysItWasInterrupted()
    {
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);
        await _first.TakeAsync(Token);

        var again = await _first.TakeAsync(Token);

        Assert.True(again?.Interrupted);
    }

    [Fact]
    public async Task Report_TakenCommand_ShowsTheOutcomeAndFreesTheSession()
    {
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);
        var taken = await TakeAsync();
        var report = new Machine.CommandReport(Machine.CommandOutcome.Refused, Generated.NewMessageText());

        await _first.ReportAsync(taken.Id, report, Token);

        var command = Assert.Single((await ReadAsync()).Commands);
        Assert.Equal((Sessions.CommandOutcome.Refused, report.Detail), (command.Outcome, command.Detail));
        Assert.True(await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token));
    }

    [Fact]
    public async Task Report_ByAnotherMachine_ChangesNothing()
    {
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);
        var taken = await TakeAsync();

        await _second.ReportAsync(taken.Id, new Machine.CommandReport(Machine.CommandOutcome.Done, null), Token);

        Assert.Null(Assert.Single((await ReadAsync()).Commands).CompletedAt);
    }

    [Fact]
    public async Task Stop_CommandAlreadyUnderWay_IsNotSentTwice()
    {
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);

        var sent = await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);

        Assert.False(sent);
    }

    [Fact]
    public async Task Take_CommandPastItsTime_GivesNothing()
    {
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);
        await AgeAsync();

        var taken = await _first.TakeAsync(Token);

        Assert.Null(taken);
    }

    [Fact]
    public async Task Expire_OnlyCommandsNobodyTook_AreOver()
    {
        await Machines.CheckInAsync(factory.SecondMachine, null, Token);
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);
        await Operator.StartAsync(Generated.NewUserId(), factory.SecondMachine, _message, Token);
        await _first.TakeAsync(Token);
        await AgeAsync();

        await factory.Services.GetRequiredService<ICommandExpiry>().ExpireCommandsAsync(Token);

        var commands = await Operator.CommandsAsync(Token);
        Assert.Null(Assert.Single(commands, command => string.Equals(command.SessionId, _sessionId, StringComparison.Ordinal)).Outcome);
        Assert.Equal(Sessions.CommandOutcome.Expired, Assert.Single(commands, command => !string.Equals(command.SessionId, _sessionId, StringComparison.Ordinal)).Outcome);
    }

    [Fact]
    public async Task Cancel_CommandNobodyTook_NeverReachesTheMachineAndFreesTheSession()
    {
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);
        var command = Assert.Single(await Operator.CommandsAsync(Token));

        var canceled = await Operator.CancelCommandAsync(Generated.NewUserId(), command.Id, Token);

        Assert.True(canceled);
        Assert.Null(await _first.TakeAsync(Token));
        Assert.True(await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token));
    }

    [Fact]
    public async Task Cancel_CommandAlreadyTaken_ChangesNothing()
    {
        await Operator.StopAsync(Generated.NewUserId(), _sessionId, Token);
        var taken = await TakeAsync();

        var canceled = await Operator.CancelCommandAsync(Generated.NewUserId(), taken.Id, Token);

        Assert.False(canceled);
        Assert.Null(Assert.Single((await ReadAsync()).Commands).Outcome);
    }

    [Fact]
    public async Task Resume_RunningSession_IsNotSent()
    {
        var sent = await Operator.ResumeAsync(Generated.NewUserId(), _sessionId, _message, Token);

        Assert.False(sent);
        Assert.Null(await _first.TakeAsync(Token));
    }

    [Fact]
    public async Task Resume_StoppedSession_ReachesItsMachine()
    {
        await Machines.ReportStatesAsync(factory.FirstMachine, [new SessionState(_sessionId, Generated.NewUtcTimestamp())], Token);

        var sent = await Operator.ResumeAsync(Generated.NewUserId(), _sessionId, _message, Token);

        Assert.True(sent);
        Assert.Equal((_sessionId, _message), ((await TakeAsync()).SessionId, (await ReadAsync()).Commands[0].Message));
    }

    [Theory]
    [InlineData(CommandEndpoints.Route)]
    [InlineData($"{CommandEndpoints.Route}/{nameof(CommandAction.Start)}")]
    public async Task Create_WithAMachineToken_CreatesNothing(string address)
    {
        using var client = new MachineClients(factory, factory.FirstMachine).CreateClient(nameof(CommandApi));

        var response = await client.PostAsJsonAsync(address, new { MachineId = factory.FirstMachine, Message = _message }, Token);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Empty(await Operator.CommandsAsync(Token));
    }

    [Fact]
    public async Task Take_WithoutAToken_IsChallenged()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsync($"{CommandEndpoints.Route}{CommandEndpoints.TakeSegment}", null, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Program_AnswersOnStandardOutput_WithWhatItWasGiven()
    {
        var options = new SessionCommandOptions(IntegrationConstants.AnswerSeconds)
        {
            Command = [PowerShellConstants.Program, PowerShellConstants.NoProfile, PowerShellConstants.Command, PowerShellConstants.EchoMessage],
        };
        var command = new Machine.TakenCommand(Generated.NewUserId(), _sessionId, SessionUploads.JsonName(nameof(CommandAction.Resume)), _message, false);

        var report = await new CommandProgram(Options.Create(options), TimeProvider.System).RunAsync(command, Token);

        Assert.Equal(new Machine.CommandReport(Machine.CommandOutcome.Done, _message), report);
    }

    private async Task AgeAsync()
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(IntegrationConstants.AgeCommands);
        await command.ExecuteNonQueryAsync(Token);
    }

    private async Task<Machine.TakenCommand> TakeAsync() =>
        await _first.TakeAsync(Token) ?? throw new InvalidOperationException("The machine was given no command.");

    private async Task<SessionDetail> ReadAsync() =>
        await Operator.FindAsync(_sessionId, Token) ?? throw new InvalidOperationException("The session was not stored.");
}
