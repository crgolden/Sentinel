namespace Sentinel.Machine;

using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

public sealed class RunQueuePipe(RunQueueCarrier carrier, TimeProvider timeProvider, IOptions<RunQueueOptions> options) : BackgroundService
{
    internal const string Unreadable = "The request is not a run queue action with everything it needs.";

    private const int ServedAndListening = 2;

    internal async Task<RunQueueAnswer> AnswerAsync(string? line, CancellationToken cancellationToken) =>
        Read(line) is { IsComplete: true } request ? await carrier.SendAsync(request, cancellationToken) : new RunQueueAnswer(null, Unreadable);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var listening = Open();
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var isConnected = await IsConnectedAsync(listening, stoppingToken);
                var taken = listening;
                listening = Open();
                await using (taken)
                {
                    if (isConnected)
                    {
                        await ServeAsync(taken, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    }
                }
            }
        }
        finally
        {
            await listening.DisposeAsync();
        }
    }

    private static RunQueueRequest? Read(string? line)
    {
        try
        {
            return string.IsNullOrWhiteSpace(line) ? null : JsonSerializer.Deserialize<RunQueueRequest>(line, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<bool> IsConnectedAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        try
        {
            await pipe.WaitForConnectionAsync(cancellationToken);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private NamedPipeServerStream Open() => new(
        Environment.ExpandEnvironmentVariables(options.Value.PipeName),
        PipeDirection.InOut,
        ServedAndListening,
        PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(pipe, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, leaveOpen: true);
        var answer = await AnswerAsync(await ReadLineAsync(reader, cancellationToken), cancellationToken);
        await writer.WriteLineAsync(JsonSerializer.Serialize(answer, JsonSerializerOptions.Web).AsMemory(), cancellationToken);
    }

    private async Task<string?> ReadLineAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.AnswerSeconds), timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);
        return await reader.ReadLineAsync(either.Token);
    }
}
