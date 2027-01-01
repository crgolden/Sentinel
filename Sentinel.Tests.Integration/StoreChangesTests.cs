namespace Sentinel.Tests.Integration;

using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Approvals;
using Sentinel.Investigations;
using Sentinel.RunQueues;
using Sentinel.RunResults;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class StoreChangesTests : IDisposable
{
    private readonly SentinelWebApplicationFactory _factory;
    private readonly StoreChanges _changes;
    private readonly ConcurrentQueue<StoreChange> _announced = [];
    private readonly string _sessionId = Generated.NewLettersOnlyToken();

    public StoreChangesTests(SentinelWebApplicationFactory factory)
    {
        _factory = factory;
        _changes = factory.Services.GetRequiredService<StoreChanges>();
        _changes.Changed += _announced.Enqueue;
    }

    private IMachineSessionStore Sessions => _factory.Services.GetRequiredService<IMachineSessionStore>();

    [Fact]
    public async Task Upload_AnnouncesTheSession()
    {
        await UploadAsync(SessionUploads.Empty());

        Assert.Contains(new StoreChange(StoreArea.Sessions, _sessionId), _announced);
    }

    [Fact]
    public async Task Upload_Handoff_AnnouncesItsReceiver()
    {
        var receiver = Generated.NewLettersOnlyToken();

        await UploadAsync(SessionUploads.Empty() with { Handoffs = [new HandoffUpload(Generated.NewLettersOnlyToken(), receiver, Generated.NewMessageText(), Generated.NewMessageText(), Generated.NewUtcTimestamp())] });

        Assert.Contains(new StoreChange(StoreArea.Sessions, receiver), _announced);
    }

    [Fact]
    public async Task Answer_AnnouncesTheSession()
    {
        var question = SessionUploads.Question();
        await UploadAsync(SessionUploads.Empty() with { Questions = [question] });
        _announced.Clear();

        await _factory.Services.GetRequiredService<IOperatorSessionStore>().AnswerAsync(Generated.NewUserId(), SessionUploads.Shown(_sessionId, question), Generated.NewMessageText(), TestContext.Current.CancellationToken);

        Assert.Contains(new StoreChange(StoreArea.Sessions, _sessionId), _announced);
    }

    [Fact]
    public async Task SaveReportContent_AnnouncesTheReport()
    {
        var report = new SessionReport(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewMessageText(), Generated.NewUtcTimestamp());
        await UploadAsync(SessionUploads.Empty() with { Reports = [report] });
        _announced.Clear();

        await Sessions.SaveReportContentAsync(_factory.FirstMachine, _sessionId, report.Id, Generated.NewMessageText(), TestContext.Current.CancellationToken);

        Assert.Contains(new StoreChange(StoreArea.Reports, _sessionId), _announced);
    }

    [Fact]
    public async Task Join_AnnouncesTheRunQueue()
    {
        await _factory.Services.GetRequiredService<IMachineRunQueueStore>().JoinAsync(_factory.FirstMachine, _sessionId, Generated.NewLettersOnlyToken(), TestContext.Current.CancellationToken);

        Assert.Contains(new StoreChange(StoreArea.RunQueue, _factory.FirstMachine), _announced);
    }

    [Fact]
    public async Task Report_RunResults_AnnouncesThem()
    {
        await _factory.Services.GetRequiredService<IMachineRunResultStore>().ReportAsync(_factory.FirstMachine, [], TestContext.Current.CancellationToken);

        Assert.Contains(new StoreChange(StoreArea.RunResults, _factory.FirstMachine), _announced);
    }

    [Fact]
    public async Task Report_Investigations_AnnouncesThem()
    {
        await _factory.Services.GetRequiredService<IMachineInvestigationStore>().ReportAsync(_factory.FirstMachine, [], TestContext.Current.CancellationToken);

        Assert.Contains(new StoreChange(StoreArea.Investigations, _factory.FirstMachine), _announced);
    }

    [Fact]
    public async Task Record_AuditEntry_AnnouncesIt()
    {
        var entry = new AuditEntry(Generated.NewUtcTimestamp(), Generated.NewUserId(), AuditAction.MessageDispatched, _sessionId, null, null);

        await _factory.Services.GetRequiredService<IAuditLog>().RecordAsync(entry);

        Assert.Contains(new StoreChange(StoreArea.Audit, entry.TargetId), _announced);
    }

    public void Dispose() => _changes.Changed -= _announced.Enqueue;

    private Task UploadAsync(SessionUpload upload) =>
        Sessions.UploadAsync(_factory.FirstMachine, _sessionId, upload, TestContext.Current.CancellationToken);
}
