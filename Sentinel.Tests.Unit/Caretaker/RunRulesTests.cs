namespace Sentinel.Tests.Unit.Caretaker;

using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Sentinel.Listeners.Caretaker;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class RunRulesTests
{
    [Fact]
    public void Outcome_WithFollowUps_ReadsThem()
    {
        // Arrange
        var followUp = new FollowUp(Generated.NewLettersOnlyToken(), Generated.NewMessageText(), Generated.NewUtcTimestamp());
        var output = JsonSerializer.Serialize(new { kind = RunOutcomeKind.Completed, followUps = new[] { followUp } }, CaretakerJson.Options);

        // Act
        var outcome = ProgramRuns.Outcome(output);

        // Assert
        Assert.Equal(followUp, Assert.Single(outcome.FollowUps));
    }

    [Fact]
    public void Outcome_Null_IsRefused()
    {
        // Arrange
        var output = JsonSerializer.Serialize<RunOutcome?>(null, CaretakerJson.Options);

        // Act
        var thrown = Record.Exception(() => ProgramRuns.Outcome(output));

        // Assert
        Assert.IsType<JsonException>(thrown);
    }

    [Fact]
    public void Outcome_WithNoKind_IsRefused()
    {
        // Arrange
        var output = JsonSerializer.Serialize(new { }, CaretakerJson.Options);

        // Act
        var thrown = Record.Exception(() => ProgramRuns.Outcome(output));

        // Assert
        Assert.IsType<JsonException>(thrown);
    }

    [Fact]
    public void Outcome_WaitingForNoQuestion_IsRefused()
    {
        // Arrange
        var output = JsonSerializer.Serialize(new { kind = RunOutcomeKind.Waiting }, CaretakerJson.Options);

        // Act
        var thrown = Record.Exception(() => ProgramRuns.Outcome(output));

        // Assert
        Assert.IsType<JsonException>(thrown);
    }

    [Fact]
    public void Outcome_KindAsANumber_IsRefused()
    {
        // Arrange
        var output = JsonSerializer.Serialize(new { kind = (int)RunOutcomeKind.Completed }, CaretakerJson.Options);

        // Act
        var thrown = Record.Exception(() => ProgramRuns.Outcome(output));

        // Assert
        Assert.IsType<JsonException>(thrown);
    }

    [Fact]
    public async Task Run_NoProgramConfigured_Fails()
    {
        // Arrange
        var runs = new ProgramRuns(TimeProvider.System, Options.Create(new RunOptions()), []);
        var request = new RunRequest(Generated.NewCount(), Generated.NewUserId(), Generated.NewLettersOnlyToken(), Generated.NewMessageText(), Generated.NewCount(), null, null);

        // Act
        var outcome = await runs.RunAsync(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RunOutcomeKind.Failed, outcome.Kind);
    }

    [Fact]
    public void StartInfo_RunAccountConfigured_WorksOnlyWhereAccountsCanBeUsed()
    {
        // Arrange
        var options = new RunOptions { Account = Account() };

        // Act
        var thrown = Record.Exception(() => AgentProcess.StartInfo([Generated.NewLettersOnlyToken()], options));

        // Assert
        Assert.Equal(RunAccounts.Refusal, thrown?.GetType());
    }

    [Fact]
    public void StartInfo_RunAccountWithVariablesToSet_IsRefused()
    {
        // Arrange
        var variables = new Dictionary<string, string>(StringComparer.Ordinal) { [Generated.NewLettersOnlyToken()] = Generated.NewText() };
        var options = new RunOptions { Account = Account(), Environment = variables };

        // Act
        var thrown = Record.Exception(() => AgentProcess.StartInfo([Generated.NewLettersOnlyToken()], options));

        // Assert
        Assert.NotNull(thrown);
    }

    [Fact]
    public void ScheduleName_OfAnEventNoTimerSent_IsNone()
    {
        // Arrange
        var sent = CaretakerFixtures.Event(EventState.Pending);

        // Act
        var name = Schedule.NameOf(sent);

        // Assert
        Assert.Null(name);
    }

    [Fact]
    public void FirstDue_LaterToday_IsToday()
    {
        // Arrange
        var at = Generated.NewTimeOfDay();
        var due = new DateTimeOffset(DateOnly.FromDateTime(Generated.NewUtcTimestamp().UtcDateTime), at, TimeSpan.Zero);
        var justBefore = new DateTimeOffset(due.Ticks - 1, TimeSpan.Zero);

        // Act
        var first = DueAt(at).FirstDue(justBefore);

        // Assert
        Assert.Equal(due, first);
    }

    [Fact]
    public void FirstDue_TimeReached_IsTomorrow()
    {
        // Arrange
        var at = Generated.NewTimeOfDay();
        var reached = new DateTimeOffset(DateOnly.FromDateTime(Generated.NewUtcTimestamp().UtcDateTime), at, TimeSpan.Zero);

        // Act
        var first = DueAt(at).FirstDue(reached);

        // Assert
        Assert.Equal(reached + Schedule.Day, first);
    }

    [Fact]
    public void Pulse_NoBeatForLongerThanAllowed_IsSilent()
    {
        // Arrange
        var options = CaretakerFixtures.Options();
        var time = new FakeTimeProvider();
        var pulse = new WorkerPulse(time, Options.Create(options));
        time.Advance(options.Silence + Generated.NewHeartbeatInterval());

        // Act
        var silent = pulse.IsSilent;

        // Assert
        Assert.True(silent);
    }

    [Fact]
    public void Pulse_BeatInTime_IsNotSilent()
    {
        // Arrange
        var options = CaretakerFixtures.Options();
        var time = new FakeTimeProvider();
        var pulse = new WorkerPulse(time, Options.Create(options));
        time.Advance(options.Silence);
        pulse.Beat();
        time.Advance(options.Silence);

        // Act
        var silent = pulse.IsSilent;

        // Assert
        Assert.False(silent);
    }

    [Fact]
    public void SilenceGauge_NoBeatSince_ReportsTheSecondsPassed()
    {
        // Arrange
        var silence = Generated.NewHeartbeatInterval();
        var time = new FakeTimeProvider();
        using var harness = new TelemetryHarness();
        using var telemetry = new CaretakerTelemetry(harness.MeterFactory, new WorkerPulse(time, Options.Create(CaretakerFixtures.Options())));
        using var gauge = harness.Capture(CaretakerTelemetry.SilenceGaugeName);
        time.Advance(silence);

        // Act
        gauge.Observe();

        // Assert
        Assert.Equal((long)silence.TotalSeconds, Assert.Single(gauge.Measurements).Value);
    }

    private static RunAccount Account() =>
        new(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewSecretValue(), Generated.NewLettersOnlyToken());

    private static Schedule DueAt(TimeOnly at) => new(Generated.NewLettersOnlyToken(), Generated.NewMessageText(), Generated.NewHeartbeatInterval(), at);
}
