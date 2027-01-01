namespace Sentinel.Tests.Integration;

using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Sentinel.Machine;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class MachineRunQueueTests : IAsyncLifetime
{
    private readonly SentinelWebApplicationFactory _factory;
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
    private readonly string _first = Generated.NewLettersOnlyToken();
    private readonly string _second = Generated.NewLettersOnlyToken();
    private readonly string _repository = Generated.NewLettersOnlyToken();
    private readonly RunQueueOptions _options = new(Generated.NewLettersOnlyToken(), IntegrationConstants.AnswerSeconds);
    private readonly RunQueueCarrier _carrier;
    private readonly RunQueuePipe _pipe;

    public MachineRunQueueTests(SentinelWebApplicationFactory factory)
    {
        _factory = factory;
        var files = new RunQueueFiles(Options.Create(new SyncOptions(_folder.FullName, Generated.NewCount(), Generated.NewCount(), Generated.NewCount())));
        _carrier = new RunQueueCarrier(new RunQueueApi(new MachineClients(factory, factory.FirstMachine)), files, TimeProvider.System, Options.Create(_options));
        _pipe = new RunQueuePipe(_carrier, TimeProvider.System, Options.Create(_options));
    }

    public async ValueTask InitializeAsync()
    {
        await using var command = _factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(IntegrationConstants.ClearRunQueues);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        await _pipe.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _pipe.StopAsync(CancellationToken.None);
        _pipe.Dispose();
        _carrier.Dispose();
        _folder.Delete(true);
    }

    [Fact]
    public async Task Pipe_EveryAction_ReachesSentinelAndAnswersTheQueue()
    {
        await AskAsync(new RunQueueRequest(RunQueueActionKind.Join, _first, _repository, null));
        var joined = await AskAsync(new RunQueueRequest(RunQueueActionKind.Join, _second, _repository, null));
        var started = await AskAsync(new RunQueueRequest(RunQueueActionKind.Start, _first, _repository, null));
        var handedOver = await AskAsync(new RunQueueRequest(RunQueueActionKind.HandOver, null, null, null));
        var expired = await AskAsync(new RunQueueRequest(RunQueueActionKind.Expire, _second, null, handedOver.Waiting[0].HeadSince));
        await AskAsync(new RunQueueRequest(RunQueueActionKind.Join, _first, _repository, null));
        var left = await AskAsync(new RunQueueRequest(RunQueueActionKind.Leave, _first, null, null));

        Assert.Equal([_first, _second], joined.Waiting.Select(run => run.SessionId));
        Assert.Equal((_first, _second), (started.Active?.SessionId, Assert.Single(started.Waiting).SessionId));
        Assert.Null(handedOver.Active);
        Assert.Empty(expired.Waiting);
        Assert.Empty(left.Waiting);
    }

    [Fact]
    public async Task Pipe_ClientLeavesWhileAnotherIsServed_KeepsServing()
    {
        await using var served = await ConnectAsync();
        var left = await ConnectAsync();
        await left.DisposeAsync();

        await AskAsync(served, new RunQueueRequest(RunQueueActionKind.List, null, null, null));

        var answered = await AskAsync(new RunQueueRequest(RunQueueActionKind.Join, _first, _repository, null));
        Assert.Equal(_first, Assert.Single(answered.Waiting).SessionId);
    }

    [Fact]
    public async Task Refresh_OperatorMovedARunToTheFront_WritesItsTurn()
    {
        await AskAsync(new RunQueueRequest(RunQueueActionKind.Join, _first, _repository, null));
        await AskAsync(new RunQueueRequest(RunQueueActionKind.Join, _second, _repository, null));
        await _factory.Services.GetRequiredService<RunQueues.IOperatorRunQueueStore>()
            .MoveAsync(_factory.FirstMachine, _second, RunQueues.QueueMove.Front, TestContext.Current.CancellationToken);

        var failure = await _carrier.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Null(failure);
        var turn = Path.Combine(_folder.FullName, IntegrationConstants.TurnFile);
        var next = JsonSerializer.Deserialize<QueuedRun>(await File.ReadAllBytesAsync(turn, TestContext.Current.CancellationToken), JsonSerializerOptions.Web);
        Assert.Equal(_second, next?.SessionId);
    }

    private static async Task<RunQueue> AskAsync(NamedPipeClientStream client, RunQueueRequest request)
    {
        await using var writer = new StreamWriter(client, leaveOpen: true);
        using var reader = new StreamReader(client, leaveOpen: true);
        await writer.WriteLineAsync(JsonSerializer.Serialize(request, JsonSerializerOptions.Web).AsMemory(), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        var line = await reader.ReadLineAsync(TestContext.Current.CancellationToken) ?? throw new InvalidOperationException("The pipe closed without an answer.");
        var answer = JsonSerializer.Deserialize<RunQueueAnswer>(line, JsonSerializerOptions.Web);
        Assert.Null(answer?.Failure);
        return answer?.Queue ?? throw new InvalidOperationException("The answer holds no queue.");
    }

    private async Task<RunQueue> AskAsync(RunQueueRequest request)
    {
        await using var client = await ConnectAsync();
        return await AskAsync(client, request);
    }

    private async Task<NamedPipeClientStream> ConnectAsync()
    {
        var client = new NamedPipeClientStream(IntegrationConstants.ThisMachine, _options.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(TestContext.Current.CancellationToken);
        return client;
    }
}
