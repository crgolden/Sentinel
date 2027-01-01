namespace Sentinel.Tests.Integration;

using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Sentinel.Listeners.Caretaker;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class CaretakerStoreTests : IAsyncLifetime
{
    private readonly SentinelWebApplicationFactory _factory;
    private readonly SettableClock _clock = new();
    private readonly CaretakerOptions _options = new(
        IntegrationConstants.CaretakerLanes,
        IntegrationConstants.CaretakerOperatorLanes,
        Generated.NewHeartbeatInterval(),
        Generated.NewHeartbeatInterval(),
        IntegrationConstants.CaretakerAttempts,
        Generated.NewHeartbeatInterval(),
        Generated.NewHeartbeatInterval(),
        TimeSpan.FromDays(Generated.NewCount()),
        Generated.NewCount());

    private readonly PostgresEventStore _store;

    public CaretakerStoreTests(SentinelWebApplicationFactory factory)
    {
        _factory = factory;
        _store = new PostgresEventStore(DataSource, _clock, Options.Create(_options));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private NpgsqlDataSource DataSource => _factory.Services.GetRequiredService<NpgsqlDataSource>();

    public async ValueTask InitializeAsync()
    {
        await using var command = DataSource.CreateCommand(IntegrationConstants.ClearCaretaker);
        await command.ExecuteNonQueryAsync(Token);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Add_SameSourceAndId_IsOneEvent()
    {
        var added = NewEvent();
        var first = await _store.AddAsync(added, Token);

        var second = await _store.AddAsync(added, Token);

        Assert.Equal(first, second);
        Assert.Single(await _store.RecentAsync(Token));
    }

    [Fact]
    public async Task Add_TextTheDatabaseCannotStore_IsStoredWithoutIt()
    {
        var added = NewEvent();

        var id = await _store.AddAsync(added with { Body = $"{added.Body}{IntegrationConstants.Unstorable}" }, Token);

        Assert.StartsWith(added.Body, (await _store.FindAsync(id, Token)).Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Claim_SecondMessageOfAConversation_WaitsForTheFirstAndSharesItsSession()
    {
        var conversation = Generated.NewLettersOnlyToken();
        await _store.AddAsync(NewEvent() with { ConversationId = conversation }, Token);
        await _store.AddAsync(NewEvent() with { ConversationId = conversation }, Token);
        var first = await ClaimAsync();

        var during = await _store.ClaimAsync(Token);
        await _store.FinishAsync(first.Id, Completed(), Token);
        var after = await ClaimAsync();

        Assert.Null(during);
        Assert.Equal(first.SessionId, after.SessionId);
    }

    [Fact]
    public async Task Claim_OperatorsMessage_GoesBeforeOlderEvents()
    {
        await _store.AddAsync(NewEvent(), Token);
        var message = await _store.AddAsync(NewEvent() with { Source = EventSource.Operator }, Token);

        var claimed = await ClaimAsync();

        Assert.Equal(message, claimed.Id);
    }

    [Fact]
    public async Task ClaimOperators_OnlyAnotherEventIsDue_TakesNothing()
    {
        await _store.AddAsync(NewEvent(), Token);

        var claimed = await _store.ClaimOperatorsAsync(Token);

        Assert.Null(claimed);
    }

    [Fact]
    public async Task ClaimOperators_AMessageIsDue_TakesIt()
    {
        await _store.AddAsync(NewEvent(), Token);
        var message = await _store.AddAsync(NewEvent() with { Source = EventSource.Operator }, Token);

        var claimed = await _store.ClaimOperatorsAsync(Token);

        Assert.Equal(message, claimed?.Id);
    }

    [Fact]
    public async Task Advance_ScheduleDue_SendsAnEventThatNamesIt()
    {
        var schedule = Daily();
        await _store.ScheduleAsync([schedule], Token);
        _clock.Now = schedule.FirstDue(_clock.Now);

        await _store.AdvanceAsync(Token);

        Assert.Equal(schedule.Name, Schedule.NameOf(await ClaimAsync()));
    }

    [Fact]
    public async Task Advance_QuestionStillOpen_LeavesTheEventWaiting()
    {
        var (waiting, _) = await WaitingAsync();
        _clock.Now += _options.AnswerDelay;

        await _store.AdvanceAsync(Token);

        Assert.Equal(EventState.Waiting, (await _store.FindAsync(waiting.Id, Token)).State);
    }

    [Fact]
    public async Task Advance_QuestionAnswered_ResumesTheEventNamingTheQuestion()
    {
        var (waiting, question) = await WaitingAsync();
        await _factory.Services.GetRequiredService<IOperatorSessionStore>().AnswerAsync(Generated.NewUserId(), SessionUploads.Shown(waiting.SessionId.ToString(), question), Generated.NewMessageText(), Token);
        _clock.Now += _options.AnswerDelay;

        await _store.AdvanceAsync(Token);

        var resumed = await ClaimAsync();
        Assert.Equal((waiting.Id, waiting.Attempts, question.Id), (resumed.Id, resumed.Attempts, resumed.QuestionId));
    }

    [Fact]
    public async Task Claim_AnotherEventWhileOneWaits_TakesIt()
    {
        await WaitingAsync();
        var other = await _store.AddAsync(NewEvent(), Token);

        var claimed = await ClaimAsync();

        Assert.Equal(other, claimed.Id);
    }

    [Fact]
    public async Task Finish_FailedAsOftenAsAllowed_GivesUpWithTheReason()
    {
        var reason = Generated.NewMessageText();
        await _store.AddAsync(NewEvent(), Token);
        var first = await ClaimAsync();
        await _store.FinishAsync(first.Id, RunOutcome.Failed(Generated.NewMessageText()), Token);
        var tooEarly = await _store.ClaimAsync(Token);
        _clock.Now += _options.RetryDelay;
        var second = await ClaimAsync();

        await _store.FinishAsync(second.Id, RunOutcome.Failed(reason), Token);

        var failed = await _store.FindAsync(first.Id, Token);
        Assert.Null(tooEarly);
        Assert.Equal((EventState.Failed, reason), (failed.State, failed.Failure));
    }

    [Fact]
    public async Task Finish_Postponed_CountsNoAttemptAndComesBackWhenAsked()
    {
        await _store.AddAsync(NewEvent(), Token);
        var first = await ClaimAsync();
        var retryAt = _clock.Now + Generated.NewHeartbeatInterval();
        await _store.FinishAsync(first.Id, new RunOutcome { Kind = RunOutcomeKind.Postponed, RetryAt = retryAt }, Token);
        var tooEarly = await _store.ClaimAsync(Token);
        _clock.Now = retryAt;

        var again = await ClaimAsync();

        Assert.Null(tooEarly);
        Assert.Equal((first.Id, first.Attempts), (again.Id, again.Attempts));
    }

    [Fact]
    public async Task Finish_AfterTheOperatorCancelled_ChangesNothing()
    {
        await _store.AddAsync(NewEvent(), Token);
        var claimed = await ClaimAsync();
        await _store.CancelAsync(claimed.Id, Token);

        await _store.FinishAsync(claimed.Id, Completed(), Token);

        Assert.Equal(EventState.Cancelled, (await _store.FindAsync(claimed.Id, Token)).State);
    }

    [Fact]
    public async Task Recover_EventLeftRunning_IsPendingAgain()
    {
        await _store.AddAsync(NewEvent(), Token);
        var claimed = await ClaimAsync();

        await _store.RecoverAsync(Token);

        Assert.Equal(claimed.Id, (await ClaimAsync()).Id);
    }

    [Fact]
    public async Task Advance_ScheduleMissedForDays_FiresOnceAndKeepsItsTimeOfDay()
    {
        var schedule = Daily();
        await _store.ScheduleAsync([schedule], Token);
        _clock.Now = schedule.FirstDue(_clock.Now).AddDays(Generated.NewCount());
        await _store.AdvanceAsync(Token);
        await _store.FinishAsync((await ClaimAsync()).Id, Completed(), Token);
        var nextDue = _clock.Now + Schedule.Day;
        _clock.Now = nextDue - Generated.NewHeartbeatInterval();
        await _store.AdvanceAsync(Token);
        var early = await _store.ClaimAsync(Token);
        _clock.Now = nextDue;

        await _store.AdvanceAsync(Token);

        Assert.Null(early);
        Assert.Equal((EventSource.Timer, schedule.Body), await SourceAndBodyAsync());
    }

    [Fact]
    public async Task Schedule_LeftOutOfTheConfiguration_FiresNoMore()
    {
        var schedule = Daily();
        await _store.ScheduleAsync([schedule], Token);

        await _store.ScheduleAsync([], Token);

        _clock.Now = schedule.FirstDue(_clock.Now);
        await _store.AdvanceAsync(Token);
        Assert.Null(await _store.ClaimAsync(Token));
    }

    [Fact]
    public async Task Schedule_AgainAfterItCameDue_DoesNotSkipIt()
    {
        var schedule = Daily();
        await _store.ScheduleAsync([schedule], Token);
        _clock.Now = schedule.FirstDue(_clock.Now);

        await _store.ScheduleAsync([schedule], Token);

        await _store.AdvanceAsync(Token);
        Assert.Equal((EventSource.Timer, schedule.Body), await SourceAndBodyAsync());
    }

    [Fact]
    public async Task Finish_WithAFollowUp_QueuesItOnceWhenDue()
    {
        var followUp = new FollowUp(Generated.NewLettersOnlyToken(), Generated.NewMessageText(), _clock.Now + Generated.NewHeartbeatInterval());
        await FollowUpAsync(followUp);
        _clock.Now = followUp.DueAt;
        await _store.AdvanceAsync(Token);

        await _store.AdvanceAsync(Token);

        Assert.Equal((EventSource.FollowUp, followUp.Body), await SourceAndBodyAsync());
        Assert.Null(await _store.ClaimAsync(Token));
    }

    [Fact]
    public async Task Finish_WithAFollowUpNamedAsASchedule_LeavesTheScheduleAlone()
    {
        var schedule = Daily();
        await _store.ScheduleAsync([schedule], Token);
        await FollowUpAsync(new FollowUp(schedule.Name, Generated.NewMessageText(), _clock.Now));
        _clock.Now = schedule.FirstDue(_clock.Now);

        await _store.AdvanceAsync(Token);

        Assert.Equal((EventSource.Timer, schedule.Body), await SourceAndBodyAsync());
    }

    [Fact]
    public async Task TryLead_WhileAnotherLeads_IsRefusedUntilItStops()
    {
        var lease = await _store.TryLeadAsync(Token);
        Assert.NotNull(lease);
        var during = await _store.TryLeadAsync(Token);
        await lease.DisposeAsync();

        await using var after = await _store.TryLeadAsync(Token);

        Assert.Null(during);
        Assert.NotNull(after);
    }

    private static NewEvent NewEvent() => new(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewMessageText());

    private static RunOutcome Completed() => new() { Kind = RunOutcomeKind.Completed, Reply = Generated.NewMessageText() };

    private static Schedule Daily() => new(Generated.NewLettersOnlyToken(), Generated.NewMessageText(), Schedule.Day, Generated.NewTimeOfDay());

    private async Task<CaretakerEvent> ClaimAsync() =>
        await _store.ClaimAsync(Token) ?? throw new InvalidOperationException("No event was due.");

    private async Task<(string Source, string Body)> SourceAndBodyAsync()
    {
        var claimed = await ClaimAsync();
        return (claimed.Source, claimed.Body);
    }

    private async Task FollowUpAsync(FollowUp followUp)
    {
        await _store.AddAsync(NewEvent(), Token);
        await _store.FinishAsync((await ClaimAsync()).Id, Completed() with { FollowUps = [followUp] }, Token);
    }

    private async Task<(CaretakerEvent Waiting, QuestionUpload Question)> WaitingAsync()
    {
        await _store.AddAsync(NewEvent(), Token);
        var claimed = await ClaimAsync();
        var question = SessionUploads.Question();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = _factory.MachineTokens.Bearer(_factory.FirstMachine, AuthorizationPolicies.SessionsScope);
        var response = await client.PutAsJsonAsync($"{SessionEndpoints.Route}/{claimed.SessionId}", SessionUploads.Empty() with { Questions = [question] }, SessionUploads.Json, Token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await _store.FinishAsync(claimed.Id, new RunOutcome { Kind = RunOutcomeKind.Waiting, Question = question.Id }, Token);
        return (claimed, question);
    }
}
