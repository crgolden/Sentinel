namespace Sentinel.Tests.Unit.Components;

using Bunit;
using Moq;
using Sentinel.Approvals;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Feeds;
using Sentinel.Investigations;
using Sentinel.RunQueues;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class LivePagesTests : IDisposable
{
    private readonly ComponentHarness _harness = new();

    [Fact]
    public void SessionsPage_NewSession_ShowsItWithoutAReload()
    {
        // Arrange
        var summary = SessionFixtures.Summary();
        _harness.Sessions.SetupSequence(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]).ReturnsAsync([summary]);
        var cut = _harness.Context.Render<SessionsPage>();

        // Act
        _harness.Changes.Announce(StoreArea.Sessions, summary.Id);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.SessionRow, summary.Id)}"));
    }

    [Fact]
    public void BoardPage_NewClaim_ShowsItWithoutAReload()
    {
        // Arrange
        var held = BoardFixtures.Claim();
        _harness.Board.SetupSequence(board => board.ClaimsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]).ReturnsAsync([held]);
        _harness.Board.Setup(board => board.HandoffsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var cut = _harness.Context.Render<BoardPage>();

        // Act
        _harness.Changes.Announce(StoreArea.Sessions, held.SessionId);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.BoardClaimRow, 0)}"));
    }

    [Fact]
    public void RunQueuePage_NewRun_ShowsItWithoutAReload()
    {
        // Arrange
        var waiting = new QueuedRun(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewUtcTimestamp(), null);
        var queue = new RunQueue(Generated.NewLettersOnlyToken(), null, [waiting]);
        _harness.RunQueues.SetupSequence(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]).ReturnsAsync([queue]);
        var cut = _harness.Context.Render<RunQueuePage>();

        // Act
        _harness.Changes.Announce(StoreArea.RunQueue, queue.MachineId);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.QueuedRun, waiting.SessionId)}"));
    }

    [Fact]
    public void RunResultsPage_NewRun_ShowsItWithoutAReload()
    {
        // Arrange
        var run = RunResultFixtures.Run();
        _harness.RunResults.SetupSequence(store => store.LatestAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]).ReturnsAsync([run]);
        var cut = _harness.Context.Render<RunResultsPage>();

        // Act
        _harness.Changes.Announce(StoreArea.RunResults, run.MachineId);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.RunResultCard, 0)}"));
    }

    [Fact]
    public void RepositoryRunsPage_NewRun_ShowsItWithoutAReload()
    {
        // Arrange
        var run = RunResultFixtures.Run();
        _harness.RunResults.SetupSequence(store => store.HistoryAsync(run.Result.Repository, It.IsAny<CancellationToken>())).ReturnsAsync([]).ReturnsAsync([run]);
        var cut = _harness.Context.Render<RepositoryRunsPage>(parameters => parameters.Add(page => page.Repository, run.Result.Repository));

        // Act
        _harness.Changes.Announce(StoreArea.RunResults, run.MachineId);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.RunResultCard, 0)}"));
    }

    [Fact]
    public void ReportsPage_NewReport_ShowsItWithoutAReload()
    {
        // Arrange
        var listed = BoardFixtures.Report();
        _harness.Listeners();
        _harness.Board.SetupSequence(board => board.ReportsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]).ReturnsAsync([listed]);
        var cut = _harness.Context.Render<ReportsPage>();

        // Act
        _harness.Changes.Announce(StoreArea.Reports, listed.SessionId);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.ReportRow, 0)}"));
    }

    [Fact]
    public void ReportPage_PageArrives_ShowsItWithoutAReload()
    {
        // Arrange
        var listed = BoardFixtures.Report();
        _harness.Board.SetupSequence(board => board.ReportContentAsync(listed.SessionId, listed.Report.Id, It.IsAny<CancellationToken>())).ReturnsAsync((string?)null).ReturnsAsync(Generated.NewMessageText());
        _harness.Board.Setup(board => board.FindReportAsync(listed.SessionId, listed.Report.Id, It.IsAny<CancellationToken>())).ReturnsAsync(listed);
        var cut = _harness.Context.Render<ReportPage>(parameters => parameters.Add(page => page.SessionId, listed.SessionId).Add(page => page.ReportId, listed.Report.Id));

        // Act
        _harness.Changes.Announce(StoreArea.Reports, listed.SessionId);

        // Assert
        Assert.NotNull(cut.WaitForElement("#report-content"));
    }

    [Fact]
    public void InvestigationsPage_NewInvestigation_ShowsItWithoutAReload()
    {
        // Arrange
        var reported = InvestigationFixtures.Reported();
        _harness.Investigations.SetupSequence(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]).ReturnsAsync([reported]);
        var cut = _harness.Context.Render<InvestigationsPage>();

        // Act
        _harness.Changes.Announce(StoreArea.Investigations, reported.MachineId);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.InvestigationRow, 0)}"));
    }

    [Fact]
    public void InvestigationPage_FirstReported_ShowsItWithoutAReload()
    {
        // Arrange
        var reported = InvestigationFixtures.Reported();
        _harness.Investigations.SetupSequence(store => store.FindAsync(reported.MachineId, reported.Investigation.Id, It.IsAny<CancellationToken>())).ReturnsAsync((ReportedInvestigation?)null).ReturnsAsync(reported);
        var cut = _harness.Context.Render<InvestigationPage>(parameters => parameters.Add(page => page.MachineId, reported.MachineId).Add(page => page.InvestigationId, reported.Investigation.Id));

        // Act
        _harness.Changes.Announce(StoreArea.Investigations, reported.MachineId);

        // Assert
        Assert.NotNull(cut.WaitForElement("#investigation-title"));
    }

    [Fact]
    public void ArtifactsPage_NewArtifact_ShowsItWithoutAReload()
    {
        // Arrange
        var listener = ListenerFixtures.Online(ListenerFixtures.Definition());
        var item = new ArtifactItem(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), ArtifactKind.Snapshot, Generated.NewUtcTimestamp(), null, null, null);
        _harness.Listeners(listener);
        _harness.Feeds.SetupSequence(feeds => feeds.GetArtifactsAsync(listener.Id)).ReturnsAsync((ArtifactFeed?)null).ReturnsAsync(new ArtifactFeed { GeneratedAt = Generated.NewUtcTimestamp(), Items = [item] });
        var cut = _harness.Context.Render<ArtifactsPage>();

        // Act
        _harness.Changes.Announce(StoreArea.Feeds, listener.Id);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.Artifact, item.Id)}"));
    }

    [Fact]
    public void AuditLogPage_NewEntry_ShowsItWithoutAReload()
    {
        // Arrange
        var entry = new AuditEntry(Generated.NewUtcTimestamp(), _harness.OperatorId, AuditAction.MessageDispatched, Generated.NewLettersOnlyToken(), null, null);
        _harness.Audit.SetupSequence(audit => audit.ReadLatestAsync(It.IsAny<int>())).ReturnsAsync([]).ReturnsAsync([entry]);
        var cut = _harness.Context.Render<AuditLogPage>();

        // Act
        _harness.Changes.Announce(StoreArea.Audit, entry.TargetId);

        // Assert
        cut.WaitForAssertion(() => Assert.Contains(entry.TargetId, cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public void SessionPage_NewQuestion_ShowsItWithoutAReload()
    {
        // Arrange
        var question = SessionFixtures.Question();
        var session = SessionFixtures.Detail();
        _harness.Sessions.SetupSequence(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session).ReturnsAsync(session with { Questions = [question] });
        var cut = _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, session.Summary.Id));

        // Act
        _harness.Changes.Announce(StoreArea.Sessions, session.Summary.Id);

        // Assert
        cut.WaitForAssertion(() => Assert.Contains(question.Question, cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SessionPage_AnotherSessionChanges_DoesNotLoadAgain()
    {
        // Arrange
        var session = SessionFixtures.Detail();
        _harness.Sessions.Setup(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        var cut = _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, session.Summary.Id));

        // Act
        _harness.Changes.Announce(StoreArea.Sessions, Generated.NewLettersOnlyToken());
        await cut.InvokeAsync(() => { });

        // Assert
        _harness.Sessions.Verify(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void SessionsPage_ChangesWhileLoading_LoadsOnceMoreForAllOfThem()
    {
        // Arrange
        var summary = SessionFixtures.Summary();
        var slow = new TaskCompletionSource<IReadOnlyList<SessionSummary>>();
        _harness.Sessions.SetupSequence(store => store.ListAsync(It.IsAny<CancellationToken>())).Returns(slow.Task).ReturnsAsync([summary]);
        var cut = _harness.Context.Render<SessionsPage>();
        _harness.Changes.Announce(StoreArea.Sessions, summary.Id);
        _harness.Changes.Announce(StoreArea.Sessions, summary.Id);
        _harness.Sessions.Invocations.Clear();

        // Act
        slow.SetResult([]);

        // Assert
        Assert.NotNull(cut.WaitForElement($"#{DisplayMapper.ElementId(ElementIds.SessionRow, summary.Id)}"));
        _harness.Sessions.Verify(store => store.ListAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SessionsPage_Closed_NoLongerLoads()
    {
        // Arrange
        _harness.Sessions.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _harness.Context.Render<SessionsPage>();
        await _harness.Context.DisposeComponentsAsync();

        // Act
        _harness.Changes.Announce(StoreArea.Sessions, Generated.NewLettersOnlyToken());

        // Assert
        _harness.Sessions.Verify(store => store.ListAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    public void Dispose() => _harness.Dispose();
}
