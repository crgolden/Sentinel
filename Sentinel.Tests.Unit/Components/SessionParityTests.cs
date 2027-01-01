namespace Sentinel.Tests.Unit.Components;

using System.Text.Json;
using Bunit;
using Moq;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionParityTests : IDisposable
{
    private readonly ComponentHarness _harness = new();

    [Fact]
    public void Goal_Recorded_ShowsWhenItWasAsked()
    {
        // Arrange
        var detail = SessionFixtures.Detail();
        var askedAt = Generated.NewUtcTimestamp();

        // Act
        var cut = Render(detail with { Summary = detail.Summary with { GoalAskedAt = askedAt } });

        // Assert
        var goal = cut.Find("#session-goal").TextContent;
        Assert.Contains(detail.Summary.Id, goal, StringComparison.Ordinal);
        Assert.Contains(DisplayMapper.Timestamp(askedAt), goal, StringComparison.Ordinal);
    }

    [Fact]
    public void Goal_Missing_SaysSo()
    {
        // Arrange
        var detail = SessionFixtures.Detail();

        // Act
        var cut = Render(detail with { Summary = detail.Summary with { Goal = null } });

        // Assert
        Assert.NotNull(cut.Find("#session-goal-empty"));
    }

    [Fact]
    public void Commit_WithFacts_ShowsWhereWhatCoverageAndReadiness()
    {
        // Arrange
        var checkout = Generated.NewLettersOnlyToken();
        var unproven = Generated.NewLettersOnlyToken();
        var verdict = Generated.NewLettersOnlyToken();
        var completedAt = Generated.NewUtcTimestamp();
        var commit = SessionFixtures.Commit() with
        {
            Detail = JsonSerializer.SerializeToElement(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [CommitFacts.CheckoutName] = checkout,
                [CommitFacts.GateStateName] = CommitFacts.CurrentGateState,
                [CommitFacts.GateVerdictName] = verdict,
                [CommitFacts.GateCompletedAtName] = completedAt,
                [CommitFacts.GateUnprovenName] = new[] { unproven },
            }),
        };

        // Act
        var cut = Render(SessionFixtures.Detail() with { CommitMessages = [commit] });

        // Assert
        var facts = cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitFacts, commit.Id)}").TextContent;
        Assert.Contains(checkout, facts, StringComparison.Ordinal);
        Assert.Contains(verdict, facts, StringComparison.Ordinal);
        Assert.Contains(DisplayMapper.Timestamp(completedAt), facts, StringComparison.Ordinal);
        Assert.Contains(CommitFacts.CurrentGateState, cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitCoverage, commit.Id)}").TextContent, StringComparison.Ordinal);
        Assert.Contains(unproven, cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitUnproven, commit.Id)}").TextContent, StringComparison.Ordinal);
        Assert.Contains(DisplayMapper.ReadyToCommit, cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitReadiness, commit.Id)}").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Commits_Committed_AreCountedNewestFirst()
    {
        // Arrange
        var earlier = Generated.NewUtcTimestamp();
        var older = SessionFixtures.Commit() with { LandedAt = earlier };
        var newer = SessionFixtures.Commit() with { MarkedAt = earlier + Generated.NewHeartbeatInterval() };

        CommitMessage[] commits = [older, newer];

        // Act
        var cut = Render(SessionFixtures.Detail() with { CommitMessages = commits });

        // Assert
        var folded = cut.Find("#commits-committed");
        Assert.Equal(
            [DisplayMapper.ElementId(ElementIds.CommitMessageCard, newer.Id), DisplayMapper.ElementId(ElementIds.CommitMessageCard, older.Id)],
            folded.QuerySelectorAll(HtmlConstants.Article).Select(card => card.Id));
        Assert.Contains($"({commits.Length})", folded.QuerySelector(HtmlConstants.Summary)?.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Commits_LandedThenMarked_AreOrderedByTheLaterTime()
    {
        // Arrange
        var earliest = Generated.NewUtcTimestamp();
        var middle = earliest + Generated.NewHeartbeatInterval();
        var markedLast = SessionFixtures.Commit() with { LandedAt = earliest, MarkedAt = middle + Generated.NewHeartbeatInterval() };
        var landed = SessionFixtures.Commit() with { LandedAt = middle };

        // Act
        var cut = Render(SessionFixtures.Detail() with { CommitMessages = [landed, markedLast] });

        // Assert
        Assert.Equal(
            [DisplayMapper.ElementId(ElementIds.CommitMessageCard, markedLast.Id), DisplayMapper.ElementId(ElementIds.CommitMessageCard, landed.Id)],
            cut.Find("#commits-committed").QuerySelectorAll(HtmlConstants.Article).Select(card => card.Id));
    }

    [Fact]
    public void Commits_Waiting_AreAlphabeticalWhateverTheirCapitals()
    {
        // Arrange
        var name = Generated.NewLettersOnlyToken();
        var first = SessionFixtures.Commit() with { Repository = name };
        var second = SessionFixtures.Commit() with { Repository = $"{name.ToUpperInvariant()}{name}" };

        // Act
        var cut = Render(SessionFixtures.Detail() with { CommitMessages = [second, first] });

        // Assert
        Assert.Equal(
            [DisplayMapper.ElementId(ElementIds.CommitMessageCard, first.Id), DisplayMapper.ElementId(ElementIds.CommitMessageCard, second.Id)],
            cut.FindAll(HtmlConstants.Article).Select(card => card.Id).Where(id => id is not null && id.StartsWith(ElementIds.CommitMessageCard, StringComparison.Ordinal)));
    }

    [Fact]
    public void Questions_Closed_AreCountedNewestFirst()
    {
        // Arrange
        var earlier = Generated.NewUtcTimestamp();
        var older = SessionFixtures.Question() with { Answer = Generated.NewMessageText(), AnsweredAt = earlier };
        var newer = SessionFixtures.Question() with { WithdrawnReason = Generated.NewMessageText(), WithdrawnAt = earlier + Generated.NewHeartbeatInterval() };

        // Act
        var cut = Render(SessionFixtures.Detail(older, newer));

        // Assert
        Assert.Equal(
            [DisplayMapper.ElementId(ElementIds.Question, newer.Id), DisplayMapper.ElementId(ElementIds.Question, older.Id)],
            cut.Find("#questions-closed").QuerySelectorAll(HtmlConstants.Article).Select(card => card.Id));
    }

    [Fact]
    public void Ask_FromChat_SaysWhereItWasAskedAndShowsItsReply()
    {
        // Arrange
        var ask = SessionFixtures.Ask() with { Source = AskSource.Chat, Reply = Generated.NewMessageText(), RepliedAt = Generated.NewUtcTimestamp() };

        // Act
        var cut = Render(SessionFixtures.Detail() with { Asks = [ask] });

        // Assert
        var card = cut.Find($"#{DisplayMapper.ElementId(ElementIds.SessionAskRow, ask.Id)}").TextContent;
        Assert.Contains(DisplayMapper.AskedInChatLabel, card, StringComparison.Ordinal);
        Assert.Contains(ask.Id.ToString(), card, StringComparison.Ordinal);
        Assert.Contains(ask.Reply, card, StringComparison.Ordinal);
    }

    [Fact]
    public void Done_Entries_AreNumberedWithLabeledEvidence()
    {
        // Arrange
        var detail = SessionFixtures.Detail();
        var entry = Assert.Single(detail.Log);

        // Act
        var cut = Render(detail);

        // Assert
        var row = cut.Find($"#{DisplayMapper.ElementId(ElementIds.LogEntryRow, entry.Id)}").TextContent;
        Assert.StartsWith($"{detail.Log.Count}", row, StringComparison.Ordinal);
        Assert.Contains($"{DisplayMapper.EvidenceLabel} {entry.Evidence}", row, StringComparison.Ordinal);
    }

    public void Dispose() => _harness.Dispose();

    private IRenderedComponent<SessionPage> Render(SessionDetail session)
    {
        _harness.Sessions.Setup(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        return _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, session.Summary.Id));
    }
}
