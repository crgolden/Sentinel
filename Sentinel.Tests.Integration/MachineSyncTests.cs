namespace Sentinel.Tests.Integration;

using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Sentinel.Machine;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class MachineSyncTests : IDisposable
{
    private readonly SentinelWebApplicationFactory _factory;
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
    private readonly string _sessionId = Generated.NewUserId().ToString();
    private readonly SessionFiles _files;
    private readonly SessionSync _sync;

    public MachineSyncTests(SentinelWebApplicationFactory factory)
    {
        _factory = factory;
        _files = new SessionFiles(Options.Create(new SyncOptions(_folder.FullName, Generated.NewCount())));
        _sync = new SessionSync(_files, new SessionApi(new MachineClients(factory, factory.FirstMachine)));
    }

    private IOperatorSessionStore Operator => _factory.Services.GetRequiredService<IOperatorSessionStore>();

    [Fact]
    public async Task Sync_AnswerGivenAfterTheUpload_ReachesTheOperatorFile()
    {
        var question = SessionUploads.Question();
        await WriteRecordAsync(SessionUploads.Empty() with { Questions = [question] });
        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);
        await Operator.AnswerAsync(Generated.NewUserId(), _sessionId, question.Id, Generated.NewMessageText(), TestContext.Current.CancellationToken);

        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        var written = await _files.ReadOperatorAsync(_sessionId, TestContext.Current.CancellationToken);
        Assert.Equal(question.Id, Assert.Single(written.Answered).Id);
    }

    [Fact]
    public async Task Sync_RecordDeleted_RestoresOneTheServerTakesBack()
    {
        var item = SessionUploads.Item();
        await WriteRecordAsync(SessionUploads.Empty() with { Questions = [SessionUploads.Question()], Items = [item], Log = [SessionUploads.LogEntry()], CommitMessages = [SessionUploads.CommitMessage()] });
        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);
        File.Delete(RecordPath());

        await _sync.RunOnceAsync(TestContext.Current.CancellationToken);
        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        var restored = JsonSerializer.Deserialize<SessionUpload>(await _files.ReadRecordAsync(_sessionId, TestContext.Current.CancellationToken), SessionUploads.Json);
        Assert.Equal(item.Id, Assert.Single(restored?.Items ?? []).Id);
        Assert.Empty(state.Refused);
    }

    [Fact]
    public async Task Sync_RecordTheServerRefuses_KeepsTheReason()
    {
        await WriteRecordAsync(SessionUploads.Empty() with { Items = [SessionUploads.Item(Generated.NewLettersOnlyToken())] });

        var state = await _sync.RunOnceAsync(TestContext.Current.CancellationToken);

        Assert.Equal(_sessionId, Assert.Single(state.Refused).Key);
        Assert.Empty(state.Sent);
    }

    public void Dispose() => _folder.Delete(true);

    private Task WriteRecordAsync(SessionUpload upload) =>
        File.WriteAllBytesAsync(RecordPath(), JsonSerializer.SerializeToUtf8Bytes(upload, SessionUploads.Json), TestContext.Current.CancellationToken);

    private string RecordPath() => Path.Combine(_folder.FullName, Path.ChangeExtension(_sessionId, IntegrationConstants.RecordExtension));
}
