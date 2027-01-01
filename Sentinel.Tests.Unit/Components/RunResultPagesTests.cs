namespace Sentinel.Tests.Unit.Components;

using Bunit;
using Moq;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.RunResults;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class RunResultPagesTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly ReportedRun _run = RunResultFixtures.Run();

    [Fact]
    public void RunResultsPage_NoRun_SaysSo()
    {
        // Arrange
        _harness.RunResults.Setup(store => store.LatestAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var cut = _harness.Context.Render<RunResultsPage>();

        // Assert
        Assert.NotNull(cut.Find("#run-results-empty"));
    }

    [Fact]
    public void RunResultsPage_Run_ShowsItsCheckoutChangesAndSteps()
    {
        // Arrange
        _harness.RunResults.Setup(store => store.LatestAsync(It.IsAny<CancellationToken>())).ReturnsAsync([_run]);

        // Act
        var cut = _harness.Context.Render<RunResultsPage>();

        // Assert
        var card = cut.Find($"#{DisplayMapper.ElementId(ElementIds.RunResultCard, 0)}").TextContent;
        Assert.Contains(_run.Result.Checkout, card, StringComparison.Ordinal);
        Assert.Contains(Assert.Single(_run.Result.OutdatedBy), card, StringComparison.Ordinal);
        Assert.Contains(Assert.Single(_run.Result.Steps).Name, card, StringComparison.Ordinal);
    }

    [Fact]
    public void RepositoryRunsPage_NoRun_SaysSo()
    {
        // Arrange
        _harness.RunResults.Setup(store => store.HistoryAsync(_run.Result.Repository, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var cut = _harness.Context.Render<RepositoryRunsPage>(parameters => parameters.Add(page => page.Repository, _run.Result.Repository));

        // Assert
        Assert.NotNull(cut.Find("#repository-runs-empty"));
    }

    [Fact]
    public void RepositoryRunsPage_Run_ShowsIt()
    {
        // Arrange
        _harness.RunResults.Setup(store => store.HistoryAsync(_run.Result.Repository, It.IsAny<CancellationToken>())).ReturnsAsync([_run]);

        // Act
        var cut = _harness.Context.Render<RepositoryRunsPage>(parameters => parameters.Add(page => page.Repository, _run.Result.Repository));

        // Assert
        Assert.Contains(_run.MachineId, cut.Find($"#{DisplayMapper.ElementId(ElementIds.RunResultCard, 0)}").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(RunVerdict.Passed, true, DisplayMapper.CurrentLabel, DisplayMapper.Success)]
    [InlineData(RunVerdict.Superseded, true, DisplayMapper.CurrentLabel, DisplayMapper.Success)]
    [InlineData(RunVerdict.Passed, false, DisplayMapper.OutdatedLabel, DisplayMapper.Warning)]
    [InlineData(RunVerdict.Running, false, DisplayMapper.RunningLabel, DisplayMapper.Info)]
    [InlineData(RunVerdict.Failed, false, DisplayMapper.FailedLabel, DisplayMapper.Danger)]
    [InlineData(RunVerdict.Stopped, false, DisplayMapper.StoppedLabel, DisplayMapper.Warning)]
    [InlineData(RunVerdict.Drifted, false, DisplayMapper.DriftedLabel, DisplayMapper.Warning)]
    [InlineData(RunVerdict.Superseded, false, DisplayMapper.SupersededLabel, DisplayMapper.Neutral)]
    [InlineData(RunVerdict.Landed, false, DisplayMapper.LandedLabel, DisplayMapper.Neutral)]
    public void RunResultsPage_Verdict_NamesAndColorsIt(RunVerdict verdict, bool current, string label, string badge)
    {
        // Arrange
        var run = _run with { Result = RunResultFixtures.Result(verdict, current) };
        _harness.RunResults.Setup(store => store.LatestAsync(It.IsAny<CancellationToken>())).ReturnsAsync([run]);

        // Act
        var cut = _harness.Context.Render<RunResultsPage>();

        // Assert
        var shown = cut.Find($"#{DisplayMapper.ElementId(ElementIds.RunResultBadge, 0)}");
        Assert.Equal(label, shown.TextContent);
        Assert.Contains(badge, shown.ClassName, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(StepVerdict.Passed, DisplayMapper.Success)]
    [InlineData(StepVerdict.Carried, DisplayMapper.Success)]
    [InlineData(StepVerdict.Failed, DisplayMapper.Danger)]
    [InlineData(StepVerdict.NotRun, DisplayMapper.Neutral)]
    [InlineData(StepVerdict.NotReached, DisplayMapper.Neutral)]
    public void BadgeClass_StepVerdict_IsColored(StepVerdict verdict, string expected)
    {
        // Act
        var badge = DisplayMapper.BadgeClass(verdict);

        // Assert
        Assert.Equal(expected, badge);
    }

    public void Dispose() => _harness.Dispose();
}
