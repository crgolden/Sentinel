namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Moq;
using Sentinel.Components;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Feeds;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class BoardPagesTests : IDisposable
{
    private readonly ComponentHarness _harness = new();

    [Fact]
    public void BoardPage_NothingHeldOrHandedOver_SaysSo()
    {
        // Arrange
        HoldBoard([], []);

        // Act
        var cut = _harness.Context.Render<BoardPage>();

        // Assert
        Assert.NotNull(cut.Find("#claims-empty"));
        Assert.NotNull(cut.Find("#handoffs-empty"));
    }

    [Fact]
    public void BoardPage_StillLoading_DoesNotSayItIsEmpty()
    {
        // Arrange
        _harness.Board.Setup(board => board.ClaimsAsync(It.IsAny<CancellationToken>())).Returns(new TaskCompletionSource<IReadOnlyList<HeldClaim>>().Task);

        // Act
        var cut = _harness.Context.Render<BoardPage>();

        // Assert
        Assert.Empty(cut.FindAll("#claims-empty"));
        Assert.Empty(cut.FindAll("#handoffs-empty"));
    }

    [Fact]
    public void BoardPage_Claim_ShowsItsFilesAndSession()
    {
        // Arrange
        var held = BoardFixtures.Claim();
        HoldBoard([held], []);

        // Act
        var cut = _harness.Context.Render<BoardPage>();

        // Assert
        Assert.Contains(Assert.Single(held.Claim.Paths), cut.Find($"#{DisplayMapper.ElementId(ElementIds.BoardClaimRow, 0)}").TextContent, StringComparison.Ordinal);
        Assert.Equal(PageRoutes.Session(held.SessionId), cut.Find($"#{DisplayMapper.ElementId(ElementIds.BoardClaimSession, 0)}").GetAttribute(AttributeNames.Href));
    }

    [Fact]
    public void BoardPage_WaitingHandoff_ShowsItsDetailAndReceiver()
    {
        // Arrange
        var handoff = BoardFixtures.Handoff();
        HoldBoard([], [handoff]);

        // Act
        var cut = _harness.Context.Render<BoardPage>();

        // Assert
        var card = cut.Find($"#{DisplayMapper.ElementId(ElementIds.HandoffCard, 0)}").TextContent;
        Assert.Contains(handoff.Detail, card, StringComparison.Ordinal);
        Assert.Contains(DisplayMapper.WaitingLabel, card, StringComparison.Ordinal);
        Assert.Equal(PageRoutes.Session(handoff.ToSessionId), cut.Find($"#{DisplayMapper.ElementId(ElementIds.HandoffTo, 0)}").GetAttribute(AttributeNames.Href));
    }

    [Fact]
    public void BoardPage_TakenHandoff_ShowsItsOutcome()
    {
        // Arrange
        var outcome = Generated.NewMessageText();
        HoldBoard([], [BoardFixtures.Handoff() with { Outcome = outcome, TakenAt = Generated.NewUtcTimestamp() }]);

        // Act
        var cut = _harness.Context.Render<BoardPage>();

        // Assert
        var card = cut.Find($"#{DisplayMapper.ElementId(ElementIds.HandoffCard, 0)}").TextContent;
        Assert.Contains(outcome, card, StringComparison.Ordinal);
        Assert.Contains(DisplayMapper.TakenLabel, card, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsPage_ReportsFromSessionsAndListeners_ShowsBoth()
    {
        // Arrange
        var listed = BoardFixtures.Report();
        var listener = ListenerFixtures.Online(ListenerFixtures.Definition());
        var published = new ArtifactItem(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), ArtifactKind.AuditReport, Generated.NewUtcTimestamp(), null, null, null);
        var log = new ArtifactItem(Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), ArtifactKind.Log, Generated.NewUtcTimestamp(), null, null, null);
        _harness.Listeners(listener);
        _harness.Board.Setup(board => board.ReportsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([listed]);
        _harness.Feeds.Setup(feeds => feeds.GetArtifactsAsync(listener.Id)).ReturnsAsync(new ArtifactFeed { GeneratedAt = Generated.NewUtcTimestamp(), Items = [published, log] });

        // Act
        var cut = _harness.Context.Render<ReportsPage>();

        // Assert
        Assert.Equal(PageRoutes.Report(listed.SessionId, listed.Report.Id), cut.Find($"#{DisplayMapper.ElementId(ElementIds.ReportLink, 0)}").GetAttribute(AttributeNames.Href));
        Assert.NotNull(cut.Find($"#{DisplayMapper.ElementId(ElementIds.Artifact, published.Id)}"));
        Assert.Empty(cut.FindAll($"#{DisplayMapper.ElementId(ElementIds.Artifact, log.Id)}"));
    }

    [Fact]
    public void ReportsPage_NoReport_SaysSo()
    {
        // Arrange
        _harness.Listeners();
        _harness.Board.Setup(board => board.ReportsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var cut = _harness.Context.Render<ReportsPage>();

        // Assert
        Assert.NotNull(cut.Find("#reports-empty"));
    }

    [Fact]
    public void ReportPage_WithContent_ShowsItInASandboxWithItsFindings()
    {
        // Arrange
        var listed = BoardFixtures.Report();
        var content = Generated.NewMessageText();

        // Act
        var cut = RenderReport(listed, content);

        // Assert
        var frame = cut.Find("#report-content");
        Assert.Equal(HtmlConstants.AllowScripts, frame.GetAttribute(AttributeNames.Sandbox));
        Assert.Equal(content, frame.GetAttribute(AttributeNames.SrcDoc));
        Assert.Contains(Assert.Single(listed.Report.Findings).Key, cut.Find("#report-findings").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportPage_WithoutContent_SaysSo()
    {
        // Arrange
        var listed = BoardFixtures.Report();

        // Act
        var cut = RenderReport(listed, null);

        // Assert
        Assert.NotNull(cut.Find("#report-no-content"));
        Assert.Empty(cut.FindAll("#report-content"));
    }

    [Fact]
    public void ReportPage_UnknownReport_SaysSo()
    {
        // Arrange
        var listed = BoardFixtures.Report();
        _harness.Board.Setup(board => board.ReportContentAsync(listed.SessionId, listed.Report.Id, It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        _harness.Board.Setup(board => board.FindReportAsync(listed.SessionId, listed.Report.Id, It.IsAny<CancellationToken>())).ReturnsAsync((ListedReport?)null);

        // Act
        var cut = _harness.Context.Render<ReportPage>(parameters => parameters.Add(page => page.SessionId, listed.SessionId).Add(page => page.ReportId, listed.Report.Id));

        // Assert
        Assert.NotNull(cut.Find("#report-missing"));
    }

    [Fact]
    public void SessionPage_ClaimsHandoffsAndReports_ShowsEach()
    {
        // Arrange
        var claim = BoardFixtures.Claim().Claim;
        var handoff = BoardFixtures.Handoff();
        var report = BoardFixtures.Report().Report;
        var session = SessionFixtures.Detail() with { Claims = [claim], Handoffs = [handoff], Reports = [report] };
        _harness.Sessions.Setup(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);

        // Act
        var cut = _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, session.Summary.Id));

        // Assert
        Assert.Contains(claim.Repository, cut.Find($"#{DisplayMapper.ElementId(ElementIds.SessionClaimRow, claim.Id)}").TextContent, StringComparison.Ordinal);
        Assert.Contains(handoff.Summary, cut.Find($"#{DisplayMapper.ElementId(ElementIds.HandoffCard, 0)}").TextContent, StringComparison.Ordinal);
        Assert.Equal(PageRoutes.Report(session.Summary.Id, report.Id), cut.Find($"#{DisplayMapper.ElementId(ElementIds.SessionReportLink, report.Id)}").GetAttribute(AttributeNames.Href));
    }

    public void Dispose() => _harness.Dispose();

    private void HoldBoard(IReadOnlyList<HeldClaim> claims, IReadOnlyList<SessionHandoff> handoffs)
    {
        _harness.Board.Setup(board => board.ClaimsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(claims);
        _harness.Board.Setup(board => board.HandoffsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(handoffs);
    }

    private IRenderedComponent<ReportPage> RenderReport(ListedReport listed, string? content)
    {
        _harness.Board.Setup(board => board.ReportContentAsync(listed.SessionId, listed.Report.Id, It.IsAny<CancellationToken>())).ReturnsAsync(content);
        _harness.Board.Setup(board => board.FindReportAsync(listed.SessionId, listed.Report.Id, It.IsAny<CancellationToken>())).ReturnsAsync(listed);
        return _harness.Context.Render<ReportPage>(parameters => parameters.Add(page => page.SessionId, listed.SessionId).Add(page => page.ReportId, listed.Report.Id));
    }
}
