namespace Sentinel.Tests.Unit.Components;

using System.Text.Json;
using Sentinel.Approvals;
using Sentinel.Components.Shared;
using Sentinel.Conversations;
using Sentinel.Feeds;
using Sentinel.Listeners;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class DisplayMapperTests
{
    [Theory]
    [InlineData(ListenerState.Online, DisplayMapper.Success)]
    [InlineData(ListenerState.Offline, DisplayMapper.Danger)]
    [InlineData(ListenerState.Misconfigured, DisplayMapper.Warning)]
    [InlineData(ListenerState.Unknown, DisplayMapper.Neutral)]
    public void ListenerState_MapsToBadge(ListenerState state, string badge)
    {
        // Act
        var actual = DisplayMapper.BadgeClass(state);

        // Assert
        Assert.Equal(badge, actual);
    }

    [Theory]
    [InlineData(ListenerHealth.Healthy, DisplayMapper.Success)]
    [InlineData(ListenerHealth.Degraded, DisplayMapper.Warning)]
    [InlineData(ListenerHealth.Unhealthy, DisplayMapper.Danger)]
    public void ListenerHealth_MapsToBadge(ListenerHealth health, string badge)
    {
        // Act
        var actual = DisplayMapper.BadgeClass(health);

        // Assert
        Assert.Equal(badge, actual);
    }

    [Theory]
    [InlineData(RunState.Running, DisplayMapper.Info)]
    [InlineData(RunState.AwaitingApproval, DisplayMapper.Warning)]
    [InlineData(RunState.Completed, DisplayMapper.Success)]
    [InlineData(RunState.Failed, DisplayMapper.Danger)]
    [InlineData(RunState.Interrupted, DisplayMapper.Neutral)]
    [InlineData(RunState.Canceled, DisplayMapper.Neutral)]
    public void RunState_MapsToBadge(RunState state, string badge)
    {
        // Act
        var actual = DisplayMapper.BadgeClass(state);

        // Assert
        Assert.Equal(badge, actual);
    }

    [Theory]
    [InlineData(ItemState.Open, DisplayMapper.Warning)]
    [InlineData(ItemState.Done, DisplayMapper.Success)]
    [InlineData(ItemState.Dropped, DisplayMapper.Neutral)]
    public void ItemState_MapsToBadge(ItemState state, string badge)
    {
        // Act
        var actual = DisplayMapper.BadgeClass(state);

        // Assert
        Assert.Equal(badge, actual);
    }

    [Fact]
    public void Commit_Ready_IsLabeledReady()
    {
        // Arrange
        var commit = SessionFixtures.Commit();

        // Act
        string[] actual = [DisplayMapper.Label(commit), DisplayMapper.BadgeClass(commit)];

        // Assert
        Assert.Equal([DisplayMapper.CommitReadyLabel, DisplayMapper.Success], actual);
    }

    [Fact]
    public void Commit_NotReady_IsLabeledNotReady()
    {
        // Arrange
        var commit = SessionFixtures.Commit() with { Ready = false };

        // Act
        string[] actual = [DisplayMapper.Label(commit), DisplayMapper.BadgeClass(commit)];

        // Assert
        Assert.Equal([DisplayMapper.CommitNotReadyLabel, DisplayMapper.Neutral], actual);
    }

    [Fact]
    public void Commit_GateRunning_IsLabeledNotReady()
    {
        // Arrange
        var facts = new Dictionary<string, string>(StringComparer.Ordinal) { [CommitFacts.GateStateName] = CommitFacts.RunningGateState };
        var commit = SessionFixtures.Commit() with { Detail = JsonSerializer.SerializeToElement(facts) };

        // Act
        string[] actual = [DisplayMapper.Label(commit), DisplayMapper.BadgeClass(commit)];

        // Assert
        Assert.Equal([DisplayMapper.CommitNotReadyLabel, DisplayMapper.Neutral], actual);
    }

    [Fact]
    public void Commit_MarkedByTheOperator_IsLabeledApartFromALanding()
    {
        // Arrange
        var commit = SessionFixtures.Commit() with { MarkedAt = Generated.NewUtcTimestamp() };

        // Act
        string[] actual = [DisplayMapper.Label(commit), DisplayMapper.BadgeClass(commit)];

        // Assert
        Assert.Equal([DisplayMapper.MarkedCommittedLabel, DisplayMapper.Neutral], actual);
    }

    [Fact]
    public void Commit_Landed_IsLabeledCommitted()
    {
        // Arrange
        var commit = SessionFixtures.Commit() with { LandedAt = Generated.NewUtcTimestamp() };

        // Act
        string[] actual = [DisplayMapper.Label(commit), DisplayMapper.BadgeClass(commit)];

        // Assert
        Assert.Equal([DisplayMapper.CommittedLabel, DisplayMapper.Neutral], actual);
    }

    [Theory]
    [InlineData(CommandOutcome.Done, DisplayMapper.DoneLabel, DisplayMapper.Success)]
    [InlineData(CommandOutcome.Refused, DisplayMapper.RefusedLabel, DisplayMapper.Warning)]
    [InlineData(CommandOutcome.Failed, DisplayMapper.FailedLabel, DisplayMapper.Danger)]
    [InlineData(CommandOutcome.Expired, DisplayMapper.ExpiredLabel, DisplayMapper.Warning)]
    [InlineData(CommandOutcome.Canceled, DisplayMapper.CanceledLabel, DisplayMapper.Neutral)]
    public void CommandOutcome_MapsToLabelAndBadge(CommandOutcome outcome, string label, string badge)
    {
        // Arrange
        var command = SessionFixtures.Command() with { Outcome = outcome };

        // Act
        string[] actual = [DisplayMapper.Label(command), DisplayMapper.BadgeClass(command)];

        // Assert
        Assert.Equal([label, badge], actual);
    }

    [Theory]
    [InlineData(ApprovalRisk.High, DisplayMapper.Danger)]
    [InlineData(ApprovalRisk.Low, DisplayMapper.Warning)]
    public void ApprovalRisk_MapsToBadge(ApprovalRisk risk, string badge)
    {
        // Act
        var actual = DisplayMapper.BadgeClass(risk);

        // Assert
        Assert.Equal(badge, actual);
    }

    [Theory]
    [InlineData(ListenerState.Online, DisplayMapper.BorderSuccess)]
    [InlineData(ListenerState.Offline, DisplayMapper.BorderDanger)]
    [InlineData(ListenerState.Misconfigured, DisplayMapper.BorderWarning)]
    [InlineData(ListenerState.Unknown, DisplayMapper.BorderNeutral)]
    public void BorderClass_ToolListener_FollowsTheState(ListenerState state, string border)
    {
        // Arrange
        var snapshot = ListenerFixtures.Online(ListenerFixtures.Definition()) with { State = state };

        // Act
        var actual = DisplayMapper.BorderClass(snapshot);

        // Assert
        Assert.Equal(border, actual);
    }

    [Fact]
    public void BorderClass_Caretaker_IsPrimary()
    {
        // Arrange
        var snapshot = ListenerFixtures.Offline(ListenerFixtures.Definition(ListenerKind.Caretaker));

        // Act
        var actual = DisplayMapper.BorderClass(snapshot);

        // Assert
        Assert.Equal(DisplayMapper.BorderPrimary, actual);
    }

    [Theory]
    [InlineData(TranscriptRole.Agent, TranscriptEntryKind.Error, DisplayMapper.EntryDanger)]
    [InlineData(TranscriptRole.Agent, TranscriptEntryKind.ApprovalRequested, DisplayMapper.EntryWarning)]
    [InlineData(TranscriptRole.Operator, TranscriptEntryKind.ApprovalDecided, DisplayMapper.EntryInfo)]
    [InlineData(TranscriptRole.System, TranscriptEntryKind.Status, DisplayMapper.EntryLight)]
    [InlineData(TranscriptRole.Operator, TranscriptEntryKind.Message, DisplayMapper.EntryPrimary)]
    [InlineData(TranscriptRole.Agent, TranscriptEntryKind.Message, DisplayMapper.EntryDefault)]
    public void EntryClass_FollowsKindThenRole(TranscriptRole role, TranscriptEntryKind kind, string expected)
    {
        // Act
        var actual = DisplayMapper.EntryClass(Transcripts.Entry(role, kind));

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Label_EveryStateAndRoleIsDistinct()
    {
        // Act
        string[][] labels =
        [
            [.. Enum.GetValues<ListenerState>().Select(DisplayMapper.Label)],
            [.. Enum.GetValues<RunState>().Select(DisplayMapper.Label)],
            [.. Enum.GetValues<TranscriptRole>().Select(DisplayMapper.Label)],
        ];

        // Assert
        Assert.All(labels, group => Assert.Equal(group.Length, group.Distinct(StringComparer.Ordinal).Count()));
    }

    [Theory]
    [InlineData(ListenerProblem.None)]
    [InlineData(ListenerProblem.Unreachable)]
    [InlineData(ListenerProblem.NoInterfaces)]
    [InlineData(ListenerProblem.InsecureInterface)]
    [InlineData(ListenerProblem.ForeignOrigin)]
    public void Label_EveryProblemHasText(ListenerProblem problem)
    {
        // Act
        var actual = DisplayMapper.Label(problem);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(actual));
    }

    [Fact]
    public void Timestamp_FormatsInUtc()
    {
        // Arrange
        var at = Generated.NewTimestampWithNonZeroOffset();

        // Act
        var actual = DisplayMapper.Timestamp(at);

        // Assert
        Assert.Equal(at.ToUniversalTime().ToString(DisplayMapper.TimestampFormat, System.Globalization.CultureInfo.InvariantCulture), actual);
    }

    [Fact]
    public void Timestamp_Missing_IsNever()
    {
        // Act
        var actual = DisplayMapper.Timestamp(null);

        // Assert
        Assert.Equal(DisplayMapper.NeverTimestamp, actual);
    }

    [Fact]
    public void Presence_FollowsWhenTheSessionWasLastSeenAndWhetherItIsOver()
    {
        // Arrange
        var now = Generated.NewUtcTimestamp();
        var longAgo = now - DisplayMapper.ActiveWindow - Generated.NewHeartbeatInterval();

        // Act
        var presences = (DisplayMapper.Presence(now, null, now), DisplayMapper.Presence(longAgo, null, now), DisplayMapper.Presence(now, now, now));

        // Assert
        Assert.Equal((SessionPresence.Active, SessionPresence.Quiet, SessionPresence.Ended), presences);
    }

    [Fact]
    public void Coverage_NoFileIsCovered_SaysNoGateCoversThem()
    {
        // Act
        var line = DisplayMapper.Coverage(new CommitFacts { GateCoveredCount = CommitFacts.NoFiles, GateState = Generated.NewLettersOnlyToken() });

        // Assert
        Assert.Equal(DisplayMapper.NoGateCoverage, line);
    }

    [Fact]
    public void Coverage_NoGateState_SaysNothing()
    {
        // Act
        var line = DisplayMapper.Coverage(new CommitFacts());

        // Assert
        Assert.Null(line);
    }

    [Fact]
    public void Coverage_GateNotCurrent_NamesItsStateAndHowManyFilesItCovers()
    {
        // Arrange
        var facts = new CommitFacts { GateState = Generated.NewLettersOnlyToken(), GateCoveredCount = Generated.NewCount(), FileCount = Generated.NewCount() };

        // Act
        var line = DisplayMapper.Coverage(facts);

        // Assert
        var covered = string.Format(System.Globalization.CultureInfo.InvariantCulture, DisplayMapper.CoveredFilesFormat, facts.GateCoveredCount, facts.FileCount);
        Assert.Equal(string.Format(System.Globalization.CultureInfo.InvariantCulture, DisplayMapper.OutdatedCoverageFormat, facts.GateState, covered), line);
    }

    [Fact]
    public void Readiness_GateRunning_IsNotReadyEvenWhenTheSessionSaidSo()
    {
        // Act
        var line = DisplayMapper.Readiness(SessionFixtures.Commit(), new CommitFacts { GateState = CommitFacts.RunningGateState });

        // Assert
        Assert.Equal($"{DisplayMapper.NotReadyToCommit} {DisplayMapper.GateRunningReason}", line);
    }

    [Fact]
    public void Readiness_NotReadyWithoutAReason_SaysNoneWasGiven()
    {
        // Act
        var line = DisplayMapper.Readiness(SessionFixtures.Commit() with { Ready = false }, new CommitFacts());

        // Assert
        Assert.Equal($"{DisplayMapper.NotReadyToCommit} {DisplayMapper.NoReasonGiven}", line);
    }

    [Fact]
    public void ElementId_JoinsThePrefixAndId()
    {
        // Arrange
        var prefix = Generated.NewLettersOnlyToken();
        var entityId = Guid.NewGuid();

        // Act
        var actual = (DisplayMapper.ElementId(prefix, entityId), DisplayMapper.ElementId(prefix, prefix));

        // Assert
        Assert.Equal(($"{prefix}-{entityId:N}", $"{prefix}-{prefix}"), actual);
    }
}
