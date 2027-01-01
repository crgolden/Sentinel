namespace Sentinel.Tests.Integration;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Components;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class BoardApiTests(SentinelWebApplicationFactory factory)
{
    private readonly string _giver = Generated.NewUserId().ToString();
    private readonly string _receiver = Generated.NewUserId().ToString();

    private IBoardReader Board => factory.Services.GetRequiredService<IBoardReader>();

    private IOperatorSessionStore Sessions => factory.Services.GetRequiredService<IOperatorSessionStore>();

    [Fact]
    public async Task Claim_UntilReleased_IsHeld()
    {
        using var client = Machine(factory.FirstMachine);
        var claim = new FileClaim(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), [Generated.NewLettersOnlyToken()], Generated.NewUtcTimestamp(), null);
        await UploadAsync(client, _giver, SessionUploads.Empty() with { Claims = [claim] });
        var held = Assert.Single(await Board.ClaimsAsync(TestContext.Current.CancellationToken), row => IsGiver(row.SessionId));

        await UploadAsync(client, _giver, SessionUploads.Empty() with { Claims = [claim with { ReleasedAt = Generated.NewUtcTimestamp() }] });

        Assert.Equal(claim.Paths, held.Claim.Paths);
        Assert.DoesNotContain(await Board.ClaimsAsync(TestContext.Current.CancellationToken), row => IsGiver(row.SessionId));
    }

    [Fact]
    public async Task Handoff_ReachesTheReceiversMachine_AndItsOutcomeTheGivers()
    {
        using var giving = Machine(factory.FirstMachine);
        using var receiving = Machine(factory.SecondMachine);
        await UploadAsync(receiving, _receiver, SessionUploads.Empty());
        var before = await ChangesAsync(receiving, IntegrationConstants.BeforeAnyChange);
        var handoff = Handoff();

        await UploadAsync(giving, _giver, SessionUploads.Empty() with { Handoffs = [handoff] });
        var given = await ChangesAsync(receiving, before.Revision);
        var receipt = new HandoffReceipt(_giver, handoff.Id, Generated.NewMessageText(), Generated.NewUtcTimestamp());
        await UploadAsync(receiving, _receiver, SessionUploads.Empty() with { Taken = [receipt] });

        Assert.Equal(handoff.Detail, Assert.Single(given.Handoffs).Detail);
        Assert.Equal(receipt.Outcome, Assert.Single((await ChangesAsync(giving, given.Revision)).Handoffs).Outcome);
    }

    [Fact]
    public async Task Handoff_UploadedAgain_IsNotGivenAgain()
    {
        using var client = Machine(factory.FirstMachine);
        var upload = SessionUploads.Empty() with { Handoffs = [Handoff()] };
        await UploadAsync(client, _giver, upload);
        var after = await ChangesAsync(client, IntegrationConstants.BeforeAnyChange);

        await UploadAsync(client, _giver, upload);

        Assert.Equal(after.Revision, (await ChangesAsync(client, after.Revision)).Revision);
    }

    [Fact]
    public async Task Handoff_TakenByASessionItDoesNotName_StaysWaiting()
    {
        using var client = Machine(factory.FirstMachine);
        var handoff = Handoff();
        await UploadAsync(client, _giver, SessionUploads.Empty() with { Handoffs = [handoff] });

        await UploadAsync(client, Generated.NewUserId().ToString(), SessionUploads.Empty() with { Taken = [new HandoffReceipt(_giver, handoff.Id, Generated.NewMessageText(), Generated.NewUtcTimestamp())] });

        Assert.Null(Assert.Single((await SessionAsync(_giver)).Handoffs).TakenAt);
    }

    [Fact]
    public async Task Report_ContentSaved_IsOnTheOperatorsPage()
    {
        using var machine = Machine(factory.FirstMachine);
        var report = Report();
        var content = Generated.NewMessageText();
        await UploadAsync(machine, _giver, SessionUploads.Empty() with { Reports = [report] });

        Assert.Equal(HttpStatusCode.NoContent, await SaveContentAsync(machine, report.Id, content));

        using var browser = factory.CreateClient();
        browser.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, Generated.NewUserId().ToString());
        browser.DefaultRequestHeaders.Add(IntegrationConstants.RoleHeader, AuthorizationPolicies.OperatorRole);
        var page = $"/{PageRoutes.Report(_giver, report.Id)}";
        Assert.Contains(content, await browser.GetStringAsync(page, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.GetAsync(page, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Report_SentAgainWithoutContent_KeepsIt()
    {
        using var client = Machine(factory.FirstMachine);
        var report = Report();
        await UploadAsync(client, _giver, SessionUploads.Empty() with { Reports = [report] });
        var content = Generated.NewMessageText();
        await SaveContentAsync(client, report.Id, content);

        await UploadAsync(client, _giver, SessionUploads.Empty() with { Reports = [report with { Title = Generated.NewDisplayName() }] });

        Assert.Equal(content, await Board.ReportContentAsync(_giver, report.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Report_ContentFromAnotherMachine_IsNotSaved()
    {
        using var client = Machine(factory.FirstMachine);
        using var other = Machine(factory.SecondMachine);
        var report = Report();
        await UploadAsync(client, _giver, SessionUploads.Empty() with { Reports = [report] });

        var status = await SaveContentAsync(other, report.Id, Generated.NewMessageText());

        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Null(await Board.ReportContentAsync(_giver, report.Id, TestContext.Current.CancellationToken));
    }

    private static SessionReport Report() => new(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewMessageText(), Generated.NewUtcTimestamp())
    {
        Findings = [new ReportFinding(Generated.NewLettersOnlyToken(), null)],
    };

    private static async Task<OperatorChanges> ChangesAsync(HttpClient client, long after) =>
        await client.GetFromJsonAsync<OperatorChanges>(QueryHelpers.AddQueryString($"{SessionEndpoints.Route}{SessionEndpoints.ChangesSegment}", nameof(after), after.ToString(CultureInfo.InvariantCulture)), SessionUploads.Json, TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The machine was sent no changes.");

    private static async Task UploadAsync(HttpClient client, string sessionId, SessionUpload upload)
    {
        var response = await client.PutAsJsonAsync($"{SessionEndpoints.Route}/{sessionId}", upload, SessionUploads.Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private HandoffUpload Handoff() => new(Generated.NewLettersOnlyToken(), _receiver, Generated.NewMessageText(), Generated.NewMessageText(), Generated.NewUtcTimestamp());

    private bool IsGiver(string sessionId) => string.Equals(sessionId, _giver, StringComparison.Ordinal);

    private async Task<HttpStatusCode> SaveContentAsync(HttpClient client, string reportId, string content)
    {
        using var body = new StringContent(content, Encoding.UTF8, MediaTypeNames.Text.Html);
        var response = await client.PutAsync($"{SessionEndpoints.Route}/{_giver}{ReportEndpoints.ReportsSegment}/{reportId}{ReportEndpoints.ContentSegment}", body, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    private async Task<SessionDetail> SessionAsync(string sessionId) =>
        await Sessions.FindAsync(sessionId, TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The session was not stored.");

    private HttpClient Machine(string clientId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(clientId, AuthorizationPolicies.SessionsScope);
        return client;
    }
}
