namespace Sentinel.Tests.Integration;

using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sentinel.Components.Shared;
using Sentinel.RunQueues;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class RunQueueApiTests(SentinelWebApplicationFactory factory) : IAsyncLifetime
{
    private readonly string _first = Generated.NewLettersOnlyToken();
    private readonly string _second = Generated.NewLettersOnlyToken();
    private readonly string _third = Generated.NewLettersOnlyToken();
    private readonly string _repository = Generated.NewLettersOnlyToken();

    private static string Active => $"{RunQueueEndpoints.Route}{RunQueueEndpoints.ActiveSegment}";

    private IOperatorRunQueueStore Operator => factory.Services.GetRequiredService<IOperatorRunQueueStore>();

    public async ValueTask InitializeAsync()
    {
        await using var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(IntegrationConstants.ClearRunQueues);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Join_AfterTheOperatorsMove_KeepsTheMove()
    {
        using var client = Machine(factory.FirstMachine);
        await JoinAsync(client, _first);
        await JoinAsync(client, _second);
        await Operator.MoveAsync(factory.FirstMachine, _second, QueueMove.Front, TestContext.Current.CancellationToken);

        var queue = await JoinAsync(client, _third);

        Assert.Equal([_second, _first, _third], SessionIds(queue));
    }

    [Fact]
    public async Task Join_Twice_KeepsItsPlace()
    {
        using var client = Machine(factory.FirstMachine);
        await JoinAsync(client, _first);
        await JoinAsync(client, _second);

        var queue = await JoinAsync(client, _first);

        Assert.Equal([_first, _second], SessionIds(queue));
    }

    [Fact]
    public async Task Join_AfterLeaving_GoesToTheBack()
    {
        using var client = Machine(factory.FirstMachine);
        await JoinAsync(client, _first);
        await JoinAsync(client, _second);
        await QueueAsync(await client.DeleteAsync(Waiting(_first), TestContext.Current.CancellationToken));

        var queue = await JoinAsync(client, _first);

        Assert.Equal([_second, _first], SessionIds(queue));
    }

    [Fact]
    public async Task HandOver_StartsTheClockOfTheFirstAlone()
    {
        using var client = Machine(factory.FirstMachine);
        await StartAsync(client, Generated.NewLettersOnlyToken());
        await JoinAsync(client, _first);
        var running = await JoinAsync(client, _second);

        var queue = await QueueAsync(await client.DeleteAsync(Active, TestContext.Current.CancellationToken));

        Assert.All(running.Waiting, run => Assert.Null(run.HeadSince));
        Assert.Null(queue.Active);
        Assert.Collection(queue.Waiting, run => Assert.NotNull(run.HeadSince), run => Assert.Null(run.HeadSince));
    }

    [Fact]
    public async Task Start_TakesTheRunOutOfTheQueue()
    {
        using var client = Machine(factory.FirstMachine);
        await JoinAsync(client, _first);
        await JoinAsync(client, _second);

        var queue = await StartAsync(client, _first);

        Assert.Equal(_first, queue.Active?.SessionId);
        Assert.Equal([_second], SessionIds(queue));
    }

    [Fact]
    public async Task Expire_FirstStillFirst_RemovesIt()
    {
        using var client = Machine(factory.FirstMachine);
        var joined = await JoinAsync(client, _first);
        await JoinAsync(client, _second);

        var queue = await ExpireAsync(client, Assert.Single(joined.Waiting));

        Assert.Equal([_second], SessionIds(queue));
    }

    [Fact]
    public async Task Expire_AfterTheOperatorMovedAnotherToTheFront_ChangesNothing()
    {
        using var client = Machine(factory.FirstMachine);
        var joined = await JoinAsync(client, _first);
        await JoinAsync(client, _second);
        await Operator.MoveAsync(factory.FirstMachine, _second, QueueMove.Front, TestContext.Current.CancellationToken);

        var queue = await ExpireAsync(client, Assert.Single(joined.Waiting));

        Assert.Equal([_second, _first], SessionIds(queue));
    }

    [Fact]
    public async Task Move_ByTheOperator_IsPushedToAListeningMachine()
    {
        using var client = Machine(factory.FirstMachine);
        await JoinAsync(client, _first);
        await JoinAsync(client, _second);
        await using var stream = await client.GetStreamAsync($"{SessionEndpoints.Route}{SessionEndpoints.ActivitySegment}", TestContext.Current.CancellationToken);
        await using var events = SseParser.Create(stream).EnumerateAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await events.MoveNextAsync();

        await Operator.MoveAsync(factory.FirstMachine, _second, QueueMove.Front, TestContext.Current.CancellationToken);

        Assert.True(await events.MoveNextAsync());
        Assert.Equal(SessionActivity.Changed, events.Current.EventType);
    }

    [Fact]
    public async Task Leave_ByAnotherMachine_ChangesNothing()
    {
        using var client = Machine(factory.FirstMachine);
        using var other = Machine(factory.SecondMachine);
        await JoinAsync(client, _first);

        await QueueAsync(await other.DeleteAsync(Waiting(_first), TestContext.Current.CancellationToken));

        Assert.Equal([_first], SessionIds(await QueueAsync(await client.GetAsync(RunQueueEndpoints.Route, TestContext.Current.CancellationToken))));
    }

    [Fact]
    public async Task Join_TextTheDatabaseCannotStore_IsRefused()
    {
        using var client = Machine(factory.FirstMachine);

        var response = await client.PutAsJsonAsync(Waiting(_first), new JoinRequest($"{_repository}{IntegrationConstants.Unstorable}"), SessionUploads.Json, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Api_WithoutAToken_IsChallenged()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(RunQueueEndpoints.Route, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Page_SignedInOperator_ShowsTheWaitingRun()
    {
        using var machine = Machine(factory.FirstMachine);
        await JoinAsync(machine, _first);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, Generated.NewUserId().ToString());
        client.DefaultRequestHeaders.Add(IntegrationConstants.RoleHeader, AuthorizationPolicies.OperatorRole);

        var page = await client.GetStringAsync("/run-queue", TestContext.Current.CancellationToken);

        Assert.Contains(DisplayMapper.ElementId(ElementIds.QueuedRun, _first), page, StringComparison.Ordinal);
    }

    private static string Waiting(string sessionId) => $"{RunQueueEndpoints.Route}{RunQueueEndpoints.WaitingSegment}/{sessionId}";

    private static IEnumerable<string> SessionIds(RunQueue queue) => queue.Waiting.Select(run => run.SessionId);

    private static async Task<RunQueue> QueueAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<RunQueue>(SessionUploads.Json, TestContext.Current.CancellationToken)
            ?? throw new InvalidOperationException("The machine was sent no queue.");
    }

    private static async Task<RunQueue> ExpireAsync(HttpClient client, QueuedRun run) =>
        await QueueAsync(await client.PostAsJsonAsync(
            $"{Waiting(run.SessionId)}{RunQueueEndpoints.ExpireSegment}",
            new ExpireRequest(run.HeadSince ?? throw new InvalidOperationException("The run is not first.")),
            SessionUploads.Json,
            TestContext.Current.CancellationToken));

    private async Task<RunQueue> JoinAsync(HttpClient client, string sessionId) =>
        await QueueAsync(await client.PutAsJsonAsync(Waiting(sessionId), new JoinRequest(_repository), SessionUploads.Json, TestContext.Current.CancellationToken));

    private async Task<RunQueue> StartAsync(HttpClient client, string sessionId) =>
        await QueueAsync(await client.PutAsJsonAsync(Active, new ActiveRun(sessionId, _repository, Generated.NewUtcTimestamp()), SessionUploads.Json, TestContext.Current.CancellationToken));

    private HttpClient Machine(string clientId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(clientId, AuthorizationPolicies.SessionsScope);
        return client;
    }
}
