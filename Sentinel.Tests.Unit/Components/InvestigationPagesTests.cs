namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Moq;
using Sentinel.Components;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Investigations;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class InvestigationPagesTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly ReportedInvestigation _reported = InvestigationFixtures.Reported();

    [Fact]
    public void InvestigationsPage_None_SaysSo()
    {
        // Arrange
        _harness.Investigations.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var cut = _harness.Context.Render<InvestigationsPage>();

        // Assert
        Assert.NotNull(cut.Find("#investigations-empty"));
    }

    [Theory]
    [InlineData(InvestigationStatus.Open, DisplayMapper.OpenLabel, DisplayMapper.Danger)]
    [InlineData(InvestigationStatus.Diagnosed, DisplayMapper.DiagnosedLabel, DisplayMapper.Warning)]
    [InlineData(InvestigationStatus.FixDrafted, DisplayMapper.FixDraftedLabel, DisplayMapper.Warning)]
    [InlineData(InvestigationStatus.FixLanded, DisplayMapper.FixLandedLabel, DisplayMapper.Info)]
    [InlineData(InvestigationStatus.FixDeployed, DisplayMapper.FixDeployedLabel, DisplayMapper.Info)]
    [InlineData(InvestigationStatus.Validated, DisplayMapper.ValidatedLabel, DisplayMapper.Success)]
    [InlineData(InvestigationStatus.Closed, DisplayMapper.ClosedLabel, DisplayMapper.Neutral)]
    public void InvestigationsPage_Status_NamesAndColorsIt(InvestigationStatus status, string label, string badge)
    {
        // Arrange
        var reported = _reported with { Investigation = _reported.Investigation with { Status = status } };
        _harness.Investigations.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([reported]);

        // Act
        var cut = _harness.Context.Render<InvestigationsPage>();

        // Assert
        var shown = cut.Find($"#{DisplayMapper.ElementId(ElementIds.InvestigationBadge, 0)}");
        Assert.Equal(label, shown.TextContent);
        Assert.Contains(badge, shown.ClassName, StringComparison.Ordinal);
        Assert.Equal(PageRoutes.Investigation(reported.MachineId, reported.Investigation.Id), cut.Find($"#{DisplayMapper.ElementId(ElementIds.InvestigationRow, 0)}").GetAttribute(AttributeNames.Href));
    }

    [Theory]
    [InlineData(DraftStatus.Ready, DisplayMapper.CommitReadyLabel, DisplayMapper.Success)]
    [InlineData(DraftStatus.Red, DisplayMapper.FailedLabel, DisplayMapper.Danger)]
    [InlineData(DraftStatus.Ungated, DisplayMapper.UntestedLabel, DisplayMapper.Warning)]
    [InlineData(DraftStatus.Changed, DisplayMapper.ChangedLabel, DisplayMapper.Warning)]
    [InlineData(DraftStatus.Outdated, DisplayMapper.OutdatedLabel, DisplayMapper.Warning)]
    [InlineData(DraftStatus.Released, DisplayMapper.ReleasedLabel, DisplayMapper.Warning)]
    [InlineData(DraftStatus.Stray, DisplayMapper.UndraftedLabel, DisplayMapper.Warning)]
    [InlineData(DraftStatus.Clean, DisplayMapper.NoEditsLabel, DisplayMapper.Neutral)]
    public void InvestigationPage_Draft_NamesAndColorsIt(DraftStatus status, string label, string badge)
    {
        // Arrange
        Known(_reported with { Investigation = _reported.Investigation with { Draft = InvestigationFixtures.Draft() with { Status = status } } });

        // Act
        var cut = Render();

        // Assert
        var shown = cut.Find("#investigation-draft-badge");
        Assert.Equal(label, shown.TextContent);
        Assert.Contains(badge, shown.ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void InvestigationPage_Known_ShowsItsCausePatchAndReport()
    {
        // Arrange
        Known(_reported);

        // Act
        var cut = Render();

        // Assert
        Assert.Equal(_reported.Investigation.Cause, cut.Find("#investigation-cause").TextContent);
        Assert.Equal(_reported.Investigation.Draft?.Patch, cut.Find("#investigation-patch").TextContent);
        Assert.Equal(Assert.Single(_reported.Investigation.Runs).Report, cut.Find($"#{DisplayMapper.ElementId(ElementIds.InvestigationReport, 0)}").TextContent);
    }

    [Fact]
    public void InvestigationPage_Unknown_SaysSo()
    {
        // Arrange
        _harness.Investigations.Setup(store => store.FindAsync(_reported.MachineId, _reported.Investigation.Id, It.IsAny<CancellationToken>())).ReturnsAsync((ReportedInvestigation?)null);

        // Act
        var cut = Render();

        // Assert
        Assert.NotNull(cut.Find("#investigation-missing"));
    }

    [Fact]
    public void Label_RunNotStarted_IsWaiting()
    {
        // Arrange
        var run = InvestigationFixtures.Run();

        // Act
        var label = DisplayMapper.Label(run);

        // Assert
        Assert.Equal(DisplayMapper.WaitingLabel, label);
    }

    [Fact]
    public void Label_RunStarted_IsRunning()
    {
        // Arrange
        var run = InvestigationFixtures.Run() with { StartedAt = Generated.NewUtcTimestamp() };

        // Act
        var label = DisplayMapper.Label(run);

        // Assert
        Assert.Equal(DisplayMapper.RunningLabel, label);
    }

    [Fact]
    public void Label_RunCompleted_IsCompleted()
    {
        // Arrange
        var run = InvestigationFixtures.Run() with { CompletedAt = Generated.NewUtcTimestamp() };

        // Act
        var label = DisplayMapper.Label(run);

        // Assert
        Assert.Equal(DisplayMapper.CompletedLabel, label);
    }

    public void Dispose() => _harness.Dispose();

    private void Known(ReportedInvestigation reported) =>
        _harness.Investigations.Setup(store => store.FindAsync(_reported.MachineId, _reported.Investigation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(reported);

    private IRenderedComponent<InvestigationPage> Render() =>
        _harness.Context.Render<InvestigationPage>(parameters => parameters
            .Add(page => page.MachineId, _reported.MachineId)
            .Add(page => page.InvestigationId, _reported.Investigation.Id));
}
