namespace Sentinel.Machine;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

public sealed class RecordWatcher(IOptions<SyncOptions> options, ActivityListener listener, TimeProvider timeProvider) : BackgroundService, IProblemSource
{
    private readonly string _folder = Path.GetFullPath(Environment.ExpandEnvironmentVariables(options.Value.RecordsFolder));

    private volatile string? _failure;

    public string? Failure => _failure;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), timeProvider);
        do
        {
            await WatchAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task WatchAsync(CancellationToken cancellationToken)
    {
        var broken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            Directory.CreateDirectory(_folder);
            using var watcher = new FileSystemWatcher(_folder);
            watcher.IncludeSubdirectories = true;
            watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
            watcher.Filters.Add($"*{JsonFiles.Extension}");
            watcher.Filters.Add($"*{SessionFiles.ReportExtension}");
            watcher.Created += OnChanged;
            watcher.Changed += OnChanged;
            watcher.Renamed += OnChanged;
            watcher.Deleted += OnChanged;
            watcher.Error += (_, error) => broken.TrySetException(error.GetException());
            watcher.EnableRaisingEvents = true;
            _failure = null;
            listener.Wake();
            await broken.Task.WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _failure = ex.Message;
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs change)
    {
        if (SessionFiles.IsWrittenByTheAgent(Path.GetRelativePath(_folder, change.FullPath)))
        {
            listener.Wake();
        }
    }
}
