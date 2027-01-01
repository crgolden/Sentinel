namespace Sentinel.Tests.Integration;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Sentinel.Machine;
using Sentinel.Tests.Integration.TestSupport;

[Trait("Category", "Integration")]
public sealed class RecordWatcherTests : IAsyncLifetime
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
    private readonly ActivityListener _listener;
    private readonly RecordWatcher _watcher;

    public RecordWatcherTests()
    {
        var options = Options.Create(new SyncOptions(_folder.FullName, Generated.NewCount(), Generated.NewCount(), Generated.NewCount()));
        var stoppedClock = new FakeTimeProvider();
        _listener = new ActivityListener(new SessionApi(new NoClients()), stoppedClock, options);
        _watcher = new RecordWatcher(options, _listener, stoppedClock);
    }

    public async ValueTask InitializeAsync()
    {
        await _watcher.StartAsync(TestContext.Current.CancellationToken);
        await _listener.WaitAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _watcher.StopAsync(CancellationToken.None);
        _watcher.Dispose();
        _listener.Dispose();
        _folder.Delete(true);
    }

    [Fact]
    public async Task Watch_RecordReplaced_StartsAPassWithoutWaitingForTheInterval()
    {
        var record = Path.Combine(_folder.FullName, Path.ChangeExtension(Generated.NewLettersOnlyToken(), IntegrationConstants.RecordExtension));
        var temporary = Path.Combine(_folder.FullName, Generated.NewLettersOnlyToken());
        await File.WriteAllTextAsync(temporary, Generated.NewText(), TestContext.Current.CancellationToken);

        File.Move(temporary, record, true);

        await _listener.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Null(_watcher.Failure);
    }

    private sealed class NoClients : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("The watcher calls nothing.");
    }
}
