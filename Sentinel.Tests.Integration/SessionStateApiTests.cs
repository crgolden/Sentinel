namespace Sentinel.Tests.Integration;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Machine;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class SessionStateApiTests(SentinelWebApplicationFactory factory)
{
    private readonly string _sessionId = Generated.NewUserId().ToString();

    private string Address => $"{SessionEndpoints.Route}/{_sessionId}";

    private IOperatorSessionStore Operator => factory.Services.GetRequiredService<IOperatorSessionStore>();

    private IMachineSessionStore Machines => factory.Services.GetRequiredService<IMachineSessionStore>();

    [Fact]
    public async Task Report_StoppedThenRunning_ReplacesTheStepsAndTheEnd()
    {
        await UploadAsync(factory.FirstMachine, SessionUploads.Empty());
        await ReportAsync(factory.FirstMachine, new SessionState(_sessionId, Generated.NewUtcTimestamp()) { Timeline = [Step()] });
        var running = new SessionState(_sessionId, null) { Timeline = [Step(), Step()] };

        await ReportAsync(factory.FirstMachine, running);

        var session = await ReadAsync();
        Assert.Null(session.Summary.StoppedAt);
        Assert.Equal(running.Timeline, session.Timeline);
    }

    [Fact]
    public async Task Report_RecordUploadedAfterTheEnd_KeepsTheEnd()
    {
        await UploadAsync(factory.FirstMachine, SessionUploads.Empty());
        await ReportAsync(factory.FirstMachine, new SessionState(_sessionId, Generated.NewUtcTimestamp()));

        await UploadAsync(factory.FirstMachine, SessionUploads.Empty());

        Assert.NotNull((await ReadAsync()).Summary.StoppedAt);
    }

    [Fact]
    public async Task Report_ByAMachineNotRunningTheSession_ChangesNothing()
    {
        await UploadAsync(factory.FirstMachine, SessionUploads.Empty());

        await ReportAsync(factory.SecondMachine, new SessionState(_sessionId, Generated.NewUtcTimestamp()) { Timeline = [Step()] });

        var session = await ReadAsync();
        Assert.Null(session.Summary.StoppedAt);
        Assert.Empty(session.Timeline);
    }

    [Fact]
    public async Task Api_WithoutAToken_IsChallenged()
    {
        using var client = factory.CreateClient();

        var response = await client.PutAsync(SessionStateEndpoints.Route, null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Decide_OpenRequest_ReachesTheMachineSigned()
    {
        var permission = Permission();
        await UploadAsync(factory.FirstMachine, SessionUploads.Empty() with { Permissions = [permission] });
        var after = (await Machines.ChangesAsync(factory.FirstMachine, IntegrationConstants.BeforeAnyChange, TestContext.Current.CancellationToken)).Revision;
        var address = QueryHelpers.AddQueryString($"{SessionEndpoints.Route}{SessionEndpoints.ChangesSegment}", nameof(after), after.ToString(CultureInfo.InvariantCulture));

        var saved = await DecideAsync(permission, PermissionDecision.Allow);

        Assert.True(saved);
        using var client = Machine(factory.FirstMachine);
        var changes = await client.GetFromJsonAsync<Sessions.OperatorChanges>(address, SessionUploads.Json, TestContext.Current.CancellationToken);
        var signature = Assert.Single(changes?.Decided ?? []).Signature;
        Assert.NotNull(signature);
        var words = JsonSerializer.Deserialize<OperatorWords>(signature.Signed, SessionUploads.Json);
        Assert.Equal(new RequestedPermission(permission.Tool, permission.Detail), words?.Permission);
    }

    [Fact]
    public async Task Decide_RequestAlreadyClosed_ChangesNothing()
    {
        var permission = Permission() with { ClosedAt = Generated.NewUtcTimestamp() };
        await UploadAsync(factory.FirstMachine, SessionUploads.Empty() with { Permissions = [permission] });

        var saved = await DecideAsync(permission, PermissionDecision.Allow);

        Assert.False(saved);
        Assert.Null(Assert.Single((await ReadAsync()).Permissions).Decision);
    }

    [Fact]
    public async Task Decide_RequestOtherThanTheOneStored_ChangesNothing()
    {
        var permission = Permission();
        await UploadAsync(factory.FirstMachine, SessionUploads.Empty() with { Permissions = [permission] });

        var saved = await DecideAsync(permission with { Detail = Generated.NewMessageText() }, PermissionDecision.Allow);

        Assert.False(saved);
        Assert.Null(Assert.Single((await ReadAsync()).Permissions).Decision);
    }

    [Fact]
    public async Task Upload_RequestChangedAfterwards_KeepsWhatTheOperatorSaw()
    {
        var permission = Permission();
        await UploadAsync(factory.FirstMachine, SessionUploads.Empty() with { Permissions = [permission] });

        await UploadAsync(factory.FirstMachine, SessionUploads.Empty() with { Permissions = [permission with { Detail = Generated.NewMessageText() }] });

        Assert.Equal(permission.Detail, Assert.Single((await ReadAsync()).Permissions).Detail);
    }

    [Fact]
    public async Task Upload_RequestCarryingADecision_IsRefused()
    {
        var body = JsonSerializer.SerializeToNode(SessionUploads.Empty() with { Permissions = [Permission()] }, SessionUploads.Json);
        var permissions = body?[SessionUploads.JsonName(nameof(SessionUpload.Permissions))]?.AsArray() ?? [];
        var permission = Assert.IsType<JsonObject>(Assert.Single(permissions));
        permission[SessionUploads.JsonName(nameof(SessionPermission.Decision))] = SessionUploads.JsonName(nameof(PermissionDecision.Allow));
        using var client = Machine(factory.FirstMachine);

        var response = await client.PutAsJsonAsync(Address, body, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static TimelineEntry Step() => new(Generated.NewUtcTimestampAtSecondPrecision(), TimelineKind.Tool, Generated.NewMessageText());

    private static PermissionUpload Permission() => new(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewMessageText(), Generated.NewUtcTimestamp(), null);

    private Task<bool> DecideAsync(PermissionUpload permission, PermissionDecision decision) =>
        Operator.DecideAsync(Generated.NewUserId(), SessionUploads.Shown(_sessionId, permission), decision, TestContext.Current.CancellationToken);

    private async Task ReportAsync(string machineId, params SessionState[] states) =>
        Assert.Null(await new OutputApi(new MachineClients(factory, machineId), OutputApi.SessionStates).SendAsync(JsonSerializer.Serialize(states, SessionUploads.Json), TestContext.Current.CancellationToken));

    private HttpClient Machine(string clientId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(clientId, AuthorizationPolicies.SessionsScope);
        return client;
    }

    private async Task UploadAsync(string machineId, SessionUpload upload)
    {
        using var client = Machine(machineId);
        var response = await client.PutAsJsonAsync(Address, upload, SessionUploads.Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<SessionDetail> ReadAsync() =>
        await Operator.FindAsync(_sessionId, TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The session was not stored.");
}
