namespace Sentinel.Tests.Integration;

using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Machine;
using Sentinel.RunResults;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class RunResultApiTests(SentinelWebApplicationFactory factory)
{
    private readonly string _repository = Generated.NewLettersOnlyToken();

    private IOperatorRunResultStore Operator => factory.Services.GetRequiredService<IOperatorRunResultStore>();

    [Fact]
    public async Task Report_RunThatCompletes_IsOneRowWithItsLastState()
    {
        var running = NewResult(RunVerdict.Running, false);
        var passed = running with
        {
            Verdict = RunVerdict.Passed,
            Current = true,
            CompletedAt = Generated.NewUtcTimestampAtSecondPrecision(),
            Steps = [new RunStep(Generated.NewDisplayName(), StepVerdict.NotRun, Generated.NewMessageText(), Generated.NewCount())],
        };

        await ReportAsync(factory.FirstMachine, running);
        await ReportAsync(factory.FirstMachine, passed);

        var stored = Assert.Single(await Operator.HistoryAsync(_repository, TestContext.Current.CancellationToken));
        Assert.Equal(factory.FirstMachine, stored.MachineId);
        Assert.Equivalent(passed, stored.Result, true);
    }

    [Fact]
    public async Task Report_NewRunOfACheckout_KeepsTheEarlierOneInHistoryOnly()
    {
        var earlier = NewResult(RunVerdict.Passed, true);
        var later = earlier with { StartedAt = earlier.StartedAt + Generated.NewHeartbeatInterval(), Verdict = RunVerdict.Failed, Current = false };

        await ReportAsync(factory.FirstMachine, earlier);
        await ReportAsync(factory.FirstMachine, later);

        var history = await Operator.HistoryAsync(_repository, TestContext.Current.CancellationToken);
        Assert.Equal([(RunVerdict.Failed, false), (RunVerdict.Passed, false)], history.Select(run => (run.Result.Verdict, run.Result.Current)));
        Assert.Equal(later.StartedAt, Assert.Single(await LatestAsync()).Result.StartedAt);
    }

    [Fact]
    public async Task Report_ByAnotherMachine_LeavesThisMachinesRunsListed()
    {
        await ReportAsync(factory.FirstMachine, NewResult(RunVerdict.Passed, true));

        await ReportAsync(factory.SecondMachine);

        Assert.True(Assert.Single(await LatestAsync()).Result.Current);
    }

    [Fact]
    public async Task Report_TextTheDatabaseCannotStore_IsRefusedAndChangesNothing()
    {
        var kept = NewResult(RunVerdict.Passed, true);
        await ReportAsync(factory.FirstMachine, kept);

        var refusal = await SendAsync(factory.FirstMachine, kept with { Checkout = $"{kept.Checkout}{IntegrationConstants.Unstorable}" });

        Assert.NotNull(refusal);
        Assert.Equal(kept.Checkout, Assert.Single(await LatestAsync()).Result.Checkout);
    }

    [Fact]
    public async Task Api_WithoutAToken_IsChallenged()
    {
        using var client = factory.CreateClient();

        var response = await client.PutAsync(RunResultEndpoints.Route, null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Page_SignedInOperator_ShowsTheCheckout()
    {
        var result = NewResult(RunVerdict.Passed, true);
        await ReportAsync(factory.FirstMachine, result);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, Generated.NewUserId().ToString());
        client.DefaultRequestHeaders.Add(IntegrationConstants.RoleHeader, AuthorizationPolicies.OperatorRole);

        var page = await client.GetStringAsync("/run-results", TestContext.Current.CancellationToken);

        Assert.Contains(result.Checkout, page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Command_Succeeds_GivesWhatItPrinted()
    {
        var command = new OutputCommand(new RunResultOptions(Generated.NewCount()) { Command = [GitCheckout.Git, GitConstants.Version] });

        var printed = await command.ReadAsync(TestContext.Current.CancellationToken);

        Assert.StartsWith(GitConstants.VersionStart, printed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Command_Environment_ReachesTheProgram()
    {
        var author = Generated.NewLettersOnlyToken();
        var options = new RunResultOptions(Generated.NewCount())
        {
            Command = [GitCheckout.Git, GitConstants.Variable, GitConstants.AuthorIdentity],
            Environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [GitConstants.AuthorName] = author, [GitConstants.AuthorEmail] = Generated.NewEmailAddress() },
        };

        var printed = await new OutputCommand(options).ReadAsync(TestContext.Current.CancellationToken);

        Assert.StartsWith(author, printed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Command_Fails_GivesTheReason()
    {
        var unknown = Generated.NewLettersOnlyToken();
        var command = new OutputCommand(new RunResultOptions(Generated.NewCount()) { Command = [GitCheckout.Git, unknown] });

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => command.ReadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(unknown, failure.Message, StringComparison.Ordinal);
    }

    private RunResult NewResult(RunVerdict verdict, bool current) => new(
        _repository,
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewUtcTimestampAtSecondPrecision(),
        null,
        verdict,
        current,
        [Generated.NewLettersOnlyToken()],
        []);

    private async Task<IEnumerable<ReportedRun>> LatestAsync() =>
        (await Operator.LatestAsync(TestContext.Current.CancellationToken)).Where(run => string.Equals(run.Result.Repository, _repository, StringComparison.Ordinal));

    private async Task ReportAsync(string machineId, params RunResult[] results) =>
        Assert.Null(await SendAsync(machineId, results));

    private Task<string?> SendAsync(string machineId, params RunResult[] results) =>
        new OutputApi(new MachineClients(factory, machineId), OutputApi.RunResults).SendAsync(JsonSerializer.Serialize(results, SessionUploads.Json), TestContext.Current.CancellationToken);
}
