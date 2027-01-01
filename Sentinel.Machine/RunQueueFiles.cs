namespace Sentinel.Machine;

using Microsoft.Extensions.Options;

public sealed class RunQueueFiles(IOptions<SyncOptions> options) : IRunQueueFiles
{
    internal const string StateName = "run-queue";

    internal const string TurnName = "turn";

    private readonly string _folder = Path.Combine(Environment.ExpandEnvironmentVariables(options.Value.RecordsFolder), SessionFiles.SyncFolder);

    public async Task<RunQueueState> ReadStateAsync(CancellationToken cancellationToken) =>
        await JsonFiles.ReadAsync<RunQueueState>(FilePath(StateName), cancellationToken) ?? RunQueueState.Unknown;

    public Task WriteStateAsync(RunQueueState state, CancellationToken cancellationToken) =>
        JsonFiles.WriteAsync(FilePath(StateName), state, true, cancellationToken);

    public Task WriteTurnAsync(QueuedRun next, CancellationToken cancellationToken) =>
        JsonFiles.WriteAsync(FilePath(TurnName), next, true, cancellationToken);

    private string FilePath(string name) => Path.Combine(_folder, $"{name}{JsonFiles.Extension}");
}
