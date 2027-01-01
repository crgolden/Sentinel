namespace Sentinel.Tests.Integration;

using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using A2A;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Sentinel.Feeds;
using Sentinel.Listeners;
using Sentinel.Listeners.Caretaker;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class CaretakerHostTests(SentinelWebApplicationFactory factory) : IAsyncLifetime
{
    private readonly CaretakerFactory _caretaker = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IEventStore Store => _caretaker.Services.GetRequiredService<IEventStore>();

    public async ValueTask InitializeAsync()
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(IntegrationConstants.ClearCaretaker);
        await command.ExecuteNonQueryAsync(Token);
    }

    public async ValueTask DisposeAsync() => await _caretaker.DisposeAsync();

    [Fact]
    public async Task Card_AsServed_IsOneSentinelAccepts()
    {
        using var client = _caretaker.CreateClient();

        var card = await client.GetFromJsonAsync<AgentCard>(A2AConstants.AgentCardPath, A2AJsonUtilities.DefaultOptions, Token);

        Assert.NotNull(card);
        Assert.Equal(ListenerProblem.None, ListenerCardValidator.Problem(card, _caretaker.PublicAddress));
        Assert.True(ListenerCardValidator.SupportsFeeds(card));
    }

    [Fact]
    public async Task Message_FromTheOperator_ReturnsTheRunsReply()
    {
        var text = Generated.NewMessageText();
        using var client = Listener();

        var response = await Agent(client).SendMessageAsync(Message(text), Token);

        Assert.Equal(TaskState.Completed, response.Task?.Status.State);
        Assert.Equal(text, Assert.Single(Assert.Single(response.Task?.Artifacts ?? []).Parts).Text);
    }

    [Fact]
    public async Task Message_RunFailsForGood_FailsTheTaskWithTheReason()
    {
        var reason = Generated.NewMessageText();
        _caretaker.Runs.Script = (_, _) => throw new InvalidOperationException(reason);
        using var client = Listener();

        var response = await Agent(client).SendMessageAsync(Message(Generated.NewMessageText()), Token);

        Assert.Equal(TaskState.Failed, response.Task?.Status.State);
        Assert.Contains(reason, response.Task?.Status.Message?.Parts.Single().Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancel_WhileTheRunWorks_StopsTheRun()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource<RunOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        _caretaker.Runs.Script = async (_, cancellationToken) =>
        {
            await using var registration = cancellationToken.Register(() => stopped.TrySetCanceled(cancellationToken));
            started.SetResult();
            return await stopped.Task;
        };
        using var client = Listener();
        await using var updates = Agent(client).SendStreamingMessageAsync(Message(Generated.NewMessageText()), Token).GetAsyncEnumerator(Token);
        Assert.True(await updates.MoveNextAsync());
        var taskId = updates.Current.Task?.Id ?? updates.Current.StatusUpdate?.TaskId;
        Assert.NotNull(taskId);
        await started.Task.WaitAsync(Token);

        await Agent(client).CancelTaskAsync(new CancelTaskRequest { Id = taskId }, Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stopped.Task.WaitAsync(Token));
        Assert.Equal(EventState.Cancelled, Assert.Single(await Store.RecentAsync(Token)).State);
    }

    [Fact]
    public async Task A2A_WithATokenForAnotherScope_IsRefused()
    {
        using var client = _caretaker.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(Generated.NewLettersOnlyToken(), AuthorizationPolicies.SessionsScope);

        var response = await client.PostAsJsonAsync(CaretakerHost.A2ARoute, Message(Generated.NewMessageText()), A2AJsonUtilities.DefaultOptions, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Alerts_SameAlertTwiceAndAResolvedOne_AreOneEvent()
    {
        using var client = Source(_caretaker.SourceKey);
        var notification = new { alerts = new[] { Alert(AlertNotification.FiringStatus), Alert(AlertConstants.ResolvedStatus) } };
        const string address = $"{EventEndpoints.Route}{EventEndpoints.AlertsSegment}";
        await client.PostAsJsonAsync(address, notification, Token);

        var response = await client.PostAsJsonAsync(address, notification, Token);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(_caretaker.Source, Assert.Single(await Store.RecentAsync(Token)).Source);
    }

    [Fact]
    public async Task Events_WithAKeyNoSourceHas_AreRefused()
    {
        using var client = Source(Generated.NewSecretValue());

        var response = await client.PostAsJsonAsync(EventEndpoints.Route, new EventRequest(Generated.NewLettersOnlyToken(), Generated.NewMessageText()), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await Store.RecentAsync(Token));
    }

    [Fact]
    public async Task Feeds_AfterARun_AreOnesSentinelReads()
    {
        using var client = Listener();
        var text = Generated.NewMessageText();
        await Agent(client).SendMessageAsync(Message(text), Token);

        var status = await client.GetFromJsonAsync<ListenerStatusFeed>(FeedContract.StatusPath, SentinelJson.Options, Token);
        var artifacts = await client.GetFromJsonAsync<ArtifactFeed>(FeedContract.ArtifactsPath, SentinelJson.Options, Token);

        Assert.Equal(ListenerHealth.Healthy, status?.Health);
        var item = Assert.Single(artifacts?.Items ?? []);
        Assert.Equal((ArtifactKind.Report, text), (item.Kind, item.Text));
    }

    [Fact]
    public async Task Upstream_OnItsOwnPort_ForwardsTheListedCall()
    {
        var response = await OnUpstreamPortAsync($"/{_caretaker.Upstream}{_caretaker.UpstreamPath}");

        Assert.Equal(StatusCodes.Status200OK, response.Response.StatusCode);
        Assert.True(_caretaker.UpstreamHandler.Requests > 0);
    }

    [Fact]
    public async Task Upstream_OnTheListenersPort_IsNotServed()
    {
        using var client = _caretaker.CreateClient();

        var response = await client.GetAsync(new Uri($"/{_caretaker.Upstream}{_caretaker.UpstreamPath}", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(_caretaker.UpstreamHandler.Requests > 0);
    }

    [Fact]
    public async Task UpstreamPort_AskedForAListenersRoute_RefusesIt()
    {
        var response = await OnUpstreamPortAsync(CaretakerHost.HealthRoute);

        Assert.Equal(StatusCodes.Status403Forbidden, response.Response.StatusCode);
    }

    [Fact]
    public async Task Health_WhileTheWorkerRuns_IsHealthy()
    {
        using var client = _caretaker.CreateClient();

        var body = await client.GetStringAsync(CaretakerHost.HealthRoute, Token);

        Assert.Equal(nameof(HealthStatus.Healthy), body);
    }

    [Fact]
    public async Task Program_GivenARequest_AnswersWithItsOutcome()
    {
        var request = Request();

        var outcome = await Program(PowerShellConstants.EchoSession).RunAsync(request, Token);

        Assert.Equal((RunOutcomeKind.Completed, request.SessionId.ToString()), (outcome.Kind, outcome.Reply));
    }

    [Fact]
    public async Task Program_ExitingWithAnError_FailsWithWhatItPrinted()
    {
        var request = Request();

        var outcome = await Program(PowerShellConstants.FailWithInput).RunAsync(request, Token);

        Assert.Equal(RunOutcomeKind.Failed, outcome.Kind);
        Assert.Contains(request.Body, outcome.Failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Program_PastItsLimit_IsStoppedWithTheProcessItStarted()
    {
        var clock = new FakeTimeProvider();
        var request = Request();
        await using var pipe = new NamedPipeServerStream(request.Source, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var running = Program(PowerShellConstants.HoldAPipeThroughAChild, clock).RunAsync(request, Token);
        await pipe.WaitForConnectionAsync(Token);
        using var reader = new StreamReader(pipe, leaveOpen: true);
        using var child = Process.GetProcessById(int.Parse(await reader.ReadLineAsync(Token) ?? throw new InvalidOperationException("The program named no child."), CultureInfo.InvariantCulture));

        clock.Advance(IntegrationConstants.RunLimit);

        Assert.Equal(RunOutcomeKind.Failed, (await running).Kind);
        await child.WaitForExitAsync(Token);
        Assert.True(child.HasExited);
    }

    [Fact]
    public async Task Program_FinishedButItsSchedulesCheckRefuses_Fails()
    {
        var schedule = Checked(PowerShellConstants.FailWithInput);
        var request = Request() with { Schedule = schedule.Name };

        var outcome = await Program(PowerShellConstants.EchoSession, TimeProvider.System, schedule).RunAsync(request, Token);

        Assert.Equal(RunOutcomeKind.Failed, outcome.Kind);
        Assert.Contains(request.Body, outcome.Failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Program_FinishedAndItsSchedulesCheckPasses_Completes()
    {
        var schedule = Checked(PowerShellConstants.Pass);

        var outcome = await Program(PowerShellConstants.EchoSession, TimeProvider.System, schedule).RunAsync(Request() with { Schedule = schedule.Name }, Token);

        Assert.Equal(RunOutcomeKind.Completed, outcome.Kind);
    }

    [Fact]
    public async Task Companion_ThatEnds_IsStartedAgain()
    {
        var name = Generated.NewLettersOnlyToken();
        var script = PowerShellConstants.AnnounceOnAPipe.Replace(PowerShellConstants.PipeNamePlace, name, StringComparison.Ordinal);
        await using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using var service = Companion(script);
        await service.StartAsync(Token);
        await pipe.WaitForConnectionAsync(Token);
        pipe.Disconnect();

        await pipe.WaitForConnectionAsync(Token);

        Assert.True(pipe.IsConnected);
        await service.StopAsync(Token);
    }

    private static IReadOnlyList<string> Script(string script) =>
        [PowerShellConstants.Program, PowerShellConstants.NoProfile, PowerShellConstants.Command, script];

    private static Schedule Checked(string script) =>
        new(Generated.NewLettersOnlyToken(), Generated.NewMessageText(), Schedule.Day, Generated.NewTimeOfDay()) { Check = Script(script) };

    private static ProgramRuns Program(string script) => Program(script, TimeProvider.System);

    private static ProgramRuns Program(string script, TimeProvider clock, params Schedule[] schedules) => new(
        clock,
        Options.Create(new RunOptions { Command = Script(script), Limit = IntegrationConstants.RunLimit }),
        schedules);

    private static RunRequest Request() =>
        new(Generated.NewCount(), Generated.NewUserId(), Generated.NewLettersOnlyToken(), Generated.NewMessageText(), Generated.NewCount(), null, null);

    private static JsonElement Alert(string status) =>
        JsonSerializer.SerializeToElement(new { status, fingerprint = Generated.NewLettersOnlyToken(), startsAt = Generated.NewUtcTimestamp() });

    private static A2AClient Agent(HttpClient client) =>
        new(new Uri(client.BaseAddress ?? throw new InvalidOperationException("The client has no address."), CaretakerHost.A2ARoute), client);

    private static SendMessageRequest Message(string text) => new()
    {
        Message = new Message { MessageId = Generated.NewUserId().ToString(), Role = Role.User, Parts = [Part.FromText(text)] },
        Metadata = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            [OperatorMessages.OperatorMetadataKey] = JsonSerializer.SerializeToElement(Generated.NewUserId()),
        },
    };

    private CompanionService Companion(string script) => new(
        _caretaker.Services.GetRequiredService<CaretakerTelemetry>(),
        TimeProvider.System,
        _caretaker.Services.GetRequiredService<IOptions<CaretakerOptions>>(),
        Options.Create(new RunOptions { Companion = Script(script) }));

    private Task<HttpContext> OnUpstreamPortAsync(string path) => _caretaker.Server.SendAsync(
        context =>
        {
            context.Connection.LocalIpAddress = IPAddress.Loopback;
            context.Connection.LocalPort = _caretaker.UpstreamPort;
            context.Request.Method = HttpMethods.Get;
            context.Request.Host = new HostString(IPAddress.Loopback.ToString(), _caretaker.UpstreamPort);
            context.Request.Path = path;
        },
        Token);

    private HttpClient Listener()
    {
        var client = _caretaker.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(Generated.NewLettersOnlyToken(), CaretakerPolicies.ListenersScope);
        return client;
    }

    private HttpClient Source(string key)
    {
        var client = _caretaker.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, key);
        return client;
    }
}
