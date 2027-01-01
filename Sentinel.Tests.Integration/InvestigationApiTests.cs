namespace Sentinel.Tests.Integration;

using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Investigations;
using Sentinel.Machine;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class InvestigationApiTests(SentinelWebApplicationFactory factory)
{
    private IOperatorInvestigationStore Operator => factory.Services.GetRequiredService<IOperatorInvestigationStore>();

    [Fact]
    public async Task Report_ChangedInvestigation_IsOneRowWithItsLastState()
    {
        var open = NewInvestigation(InvestigationStatus.Open);
        var drafted = open with
        {
            Status = InvestigationStatus.FixDrafted,
            Cause = Generated.NewMessageText(),
            Runs = [new InvestigationRun(Generated.NewLettersOnlyToken(), Generated.NewUtcTimestampAtSecondPrecision(), Generated.NewUtcTimestampAtSecondPrecision(), null, null, Generated.NewLettersOnlyToken(), null)],
            Draft = new InvestigationDraft(Generated.NewLettersOnlyToken(), null, DraftStatus.Ungated, null, [Generated.NewLettersOnlyToken()], Generated.NewMessageText()),
        };

        await ReportAsync(open);
        await ReportAsync(drafted);

        Assert.Equivalent(drafted, (await FindAsync(open))?.Investigation, true);
    }

    [Fact]
    public async Task Report_WithoutAnEarlierOne_KeepsIt()
    {
        var kept = NewInvestigation(InvestigationStatus.Closed);
        await ReportAsync(kept);

        await ReportAsync(NewInvestigation(InvestigationStatus.Open));

        Assert.NotNull(await FindAsync(kept));
    }

    [Fact]
    public async Task List_ClosedChangedLast_StillComesAfterAnOpenOne()
    {
        var open = NewInvestigation(InvestigationStatus.Open);
        var closed = NewInvestigation(InvestigationStatus.Closed) with { ChangedAt = open.ChangedAt + Generated.NewHeartbeatInterval() };
        await ReportAsync(open, closed);

        var listed = await Operator.ListAsync(TestContext.Current.CancellationToken);

        string[] reported = [open.Id, closed.Id];
        Assert.Equal(reported, listed.Select(row => row.Investigation.Id).Where(id => reported.Contains(id, StringComparer.Ordinal)));
    }

    [Fact]
    public async Task Report_TextTheDatabaseCannotStore_IsRefusedAndChangesNothing()
    {
        var kept = NewInvestigation(InvestigationStatus.Open);
        await ReportAsync(kept);

        var refusal = await SendAsync(kept with { Summary = $"{kept.Summary}{IntegrationConstants.Unstorable}" });

        Assert.NotNull(refusal);
        Assert.Equal(kept.Summary, (await FindAsync(kept))?.Investigation.Summary);
    }

    [Fact]
    public async Task Api_WithoutAToken_IsChallenged()
    {
        using var client = factory.CreateClient();

        var response = await client.PutAsync(InvestigationEndpoints.Route, null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Investigation NewInvestigation(InvestigationStatus status) => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        status,
        Generated.NewLettersOnlyToken(),
        null,
        null,
        Generated.NewUtcTimestampAtSecondPrecision(),
        Generated.NewUtcTimestampAtSecondPrecision(),
        [],
        null);

    private Task<ReportedInvestigation?> FindAsync(Investigation investigation) =>
        Operator.FindAsync(factory.FirstMachine, investigation.Id, TestContext.Current.CancellationToken);

    private async Task ReportAsync(params Investigation[] investigations) => Assert.Null(await SendAsync(investigations));

    private Task<string?> SendAsync(params Investigation[] investigations) =>
        new OutputApi(new MachineClients(factory, factory.FirstMachine), OutputApi.Investigations).SendAsync(JsonSerializer.Serialize(investigations, SessionUploads.Json), TestContext.Current.CancellationToken);
}
