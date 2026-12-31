namespace Sentinel.Tests.Integration;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sentinel.Components.Shared;
using Sentinel.Migrations;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class SessionApiTests(SentinelWebApplicationFactory factory)
{
    private readonly string _sessionId = Generated.NewUserId().ToString();

    private string Address => $"{SessionEndpoints.Route}/{_sessionId}";

    private IOperatorSessionStore Operator => factory.Services.GetRequiredService<IOperatorSessionStore>();

    [Fact]
    public async Task Upload_ThenRead_ReturnsEverySection()
    {
        using var client = Machine(factory.FirstMachine);
        var question = SessionUploads.Question();
        var item = SessionUploads.Item(question.Id);
        var entry = SessionUploads.LogEntry();
        var commit = SessionUploads.CommitMessage();
        var upload = SessionUploads.Empty() with { Questions = [question], Items = [item], Log = [entry], CommitMessages = [commit] };

        await UploadAsync(client, upload);

        var session = await ReadAsync();
        Assert.Equal(upload.Goal, session.Summary.Goal);
        Assert.Equal(factory.FirstMachine, session.Summary.MachineId);
        Assert.Equal(question.Options, Assert.Single(session.Questions).Options);
        var savedItem = Assert.Single(session.Items);
        Assert.Equal(question.Id, savedItem.QuestionId);
        Assert.True(JsonElement.DeepEquals(item.Detail, savedItem.Detail));
        Assert.Equal(entry.Evidence, Assert.Single(session.Log).Evidence);
        Assert.Equal(commit.Message, Assert.Single(session.CommitMessages).Message);
    }

    [Fact]
    public async Task Upload_LeavingARowOut_KeepsIt()
    {
        using var client = Machine(factory.FirstMachine);
        var item = SessionUploads.Item();
        await UploadAsync(client, SessionUploads.Empty() with { Items = [item] });

        await UploadAsync(client, SessionUploads.Empty());

        Assert.Equal(item.Id, Assert.Single((await ReadAsync()).Items).Id);
    }

    [Fact]
    public async Task Upload_QuestionCarryingAnAnswer_IsRefused()
    {
        using var client = Machine(factory.FirstMachine);
        var body = JsonSerializer.SerializeToNode(SessionUploads.Empty() with { Questions = [SessionUploads.Question()] }, SessionUploads.Json);
        var questions = body?[SessionUploads.JsonName(nameof(SessionUpload.Questions))]?.AsArray() ?? [];
        var question = Assert.IsType<JsonObject>(Assert.Single(questions));
        question[SessionUploads.JsonName(nameof(SessionQuestion.Answer))] = Generated.NewMessageText();

        var response = await client.PutAsJsonAsync(Address, body, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Address, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Upload_ItemWaitingOnAnUnknownQuestion_IsRefusedWhole()
    {
        using var client = Machine(factory.FirstMachine);
        var upload = SessionUploads.Empty() with { Items = [SessionUploads.Item(Generated.NewLettersOnlyToken())] };

        var response = await client.PutAsJsonAsync(Address, upload, SessionUploads.Json, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Address, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Answer_ReachesOnlyTheMachineRunningTheSession()
    {
        using var client = Machine(factory.FirstMachine);
        using var other = Machine(factory.SecondMachine);
        var question = SessionUploads.Question();
        await UploadAsync(client, SessionUploads.Empty() with { Questions = [question] });
        var before = await ChangesAsync(client, IntegrationConstants.BeforeAnyChange);
        var answer = Generated.NewMessageText();

        var saved = await Operator.AnswerAsync(Generated.NewUserId(), _sessionId, question.Id, answer, TestContext.Current.CancellationToken);

        Assert.True(saved);
        var after = await ChangesAsync(client, before.Revision);
        Assert.Equal(answer, Assert.Single(after.Answered).Answer);
        Assert.Empty((await ChangesAsync(client, after.Revision)).Answered);
        Assert.DoesNotContain((await ChangesAsync(other, IntegrationConstants.BeforeAnyChange)).Answered, answered => string.Equals(answered.SessionId, _sessionId, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Answer_SentToTheMachine_CarriesASignatureOfItsWords()
    {
        using var client = Machine(factory.FirstMachine);
        var question = SessionUploads.Question();
        await UploadAsync(client, SessionUploads.Empty() with { Questions = [question] });
        var before = await ChangesAsync(client, IntegrationConstants.BeforeAnyChange);
        var answer = Generated.NewMessageText();
        await Operator.AnswerAsync(Generated.NewUserId(), _sessionId, question.Id, answer, TestContext.Current.CancellationToken);

        var signature = Assert.Single((await ChangesAsync(client, before.Revision)).Answered).Signature;

        Assert.NotNull(signature);
        Assert.True(factory.SigningKey.VerifyData(Encoding.UTF8.GetBytes(signature.Signed), Convert.FromBase64String(signature.Value), HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
        var words = JsonSerializer.Deserialize<OperatorWords>(signature.Signed, SessionUploads.Json);
        Assert.Equal((answer, question.Question), (words?.Text, words?.About?.Question));
    }

    [Fact]
    public async Task Answer_GivenWhileTheSessionWasElsewhere_ReachesTheMachineItReturnsTo()
    {
        using var client = Machine(factory.FirstMachine);
        using var other = Machine(factory.SecondMachine);
        var question = SessionUploads.Question();
        var upload = SessionUploads.Empty() with { Questions = [question] };
        await UploadAsync(client, upload);
        await UploadAsync(other, upload);
        await Operator.AnswerAsync(Generated.NewUserId(), _sessionId, question.Id, Generated.NewMessageText(), TestContext.Current.CancellationToken);
        var meanwhile = await ChangesAsync(client, IntegrationConstants.BeforeAnyChange);

        await UploadAsync(client, upload);

        Assert.Equal(question.Id, Assert.Single((await ChangesAsync(client, meanwhile.Revision)).Answered).Id);
    }

    [Fact]
    public async Task Activity_AnswerGiven_IsPushedToAListeningMachine()
    {
        using var client = Machine(factory.FirstMachine);
        var question = SessionUploads.Question();
        await UploadAsync(client, SessionUploads.Empty() with { Questions = [question] });
        await using var stream = await client.GetStreamAsync($"{SessionEndpoints.Route}{SessionEndpoints.ActivitySegment}", TestContext.Current.CancellationToken);
        await using var events = SseParser.Create(stream).EnumerateAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await events.MoveNextAsync();

        await Operator.AnswerAsync(Generated.NewUserId(), _sessionId, question.Id, Generated.NewMessageText(), TestContext.Current.CancellationToken);

        Assert.True(await events.MoveNextAsync());
        Assert.Equal(SessionActivity.Changed, events.Current.EventType);
    }

    [Fact]
    public async Task SessionIds_ListOnlyTheMachinesOwnSessions()
    {
        using var client = Machine(factory.FirstMachine);
        using var other = Machine(factory.SecondMachine);
        await UploadAsync(client, SessionUploads.Empty());

        Assert.Contains(_sessionId, await SessionIdsAsync(client));
        Assert.DoesNotContain(_sessionId, await SessionIdsAsync(other));
    }

    [Fact]
    public async Task Land_CommitUploadedAgainUnchanged_StaysLanded()
    {
        using var client = Machine(factory.FirstMachine);
        var commit = SessionUploads.CommitMessage();
        var upload = SessionUploads.Empty() with { CommitMessages = [commit] };
        await UploadAsync(client, upload);

        await LandAsync(client, commit.Id);
        await UploadAsync(client, upload);

        Assert.NotNull(Assert.Single((await ReadAsync()).CommitMessages).LandedAt);
    }

    [Fact]
    public async Task Land_ByAMachineNotRunningTheSession_ChangesNothing()
    {
        using var client = Machine(factory.FirstMachine);
        using var other = Machine(factory.SecondMachine);
        var commit = SessionUploads.CommitMessage();
        await UploadAsync(client, SessionUploads.Empty() with { CommitMessages = [commit] });

        await LandAsync(other, commit.Id);

        Assert.Null(Assert.Single((await ReadAsync()).CommitMessages).LandedAt);
    }

    [Fact]
    public async Task Upload_TextTheDatabaseCannotStore_IsRefused()
    {
        using var client = Machine(factory.FirstMachine);
        var upload = SessionUploads.Empty() with { Log = [SessionUploads.LogEntry() with { Summary = $"{Generated.NewText()}{IntegrationConstants.Unstorable}" }] };

        var response = await client.PutAsJsonAsync(Address, upload, SessionUploads.Json, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Answer_AnAnsweredQuestion_ChangesNothing()
    {
        using var client = Machine(factory.FirstMachine);
        var question = SessionUploads.Question();
        var upload = SessionUploads.Empty() with { Questions = [question] };
        await UploadAsync(client, upload);
        var answer = Generated.NewMessageText();
        await Operator.AnswerAsync(Generated.NewUserId(), _sessionId, question.Id, answer, TestContext.Current.CancellationToken);

        var savedAgain = await Operator.AnswerAsync(Generated.NewUserId(), _sessionId, question.Id, Generated.NewMessageText(), TestContext.Current.CancellationToken);
        await UploadAsync(client, upload with { Questions = [question with { WithdrawnAt = Generated.NewUtcTimestamp(), WithdrawnReason = Generated.NewMessageText() }] });

        Assert.False(savedAgain);
        var stored = Assert.Single((await ReadAsync()).Questions);
        Assert.Equal(answer, stored.Answer);
        Assert.Null(stored.WithdrawnAt);
    }

    [Fact]
    public async Task Ask_ReachesTheMachine_AndItsReplyIsKept()
    {
        using var client = Machine(factory.FirstMachine);
        await UploadAsync(client, SessionUploads.Empty());
        var before = await ChangesAsync(client, IntegrationConstants.BeforeAnyChange);
        var text = Generated.NewMessageText();
        await Operator.AskAsync(Generated.NewUserId(), _sessionId, text, TestContext.Current.CancellationToken);
        var ask = Assert.Single((await ChangesAsync(client, before.Revision)).Asked);
        var reply = new AskReply(ask.Id, Generated.NewMessageText(), Generated.NewUtcTimestamp());

        await UploadAsync(client, SessionUploads.Empty() with { Replies = [reply] });

        Assert.Equal(text, ask.Question);
        Assert.Equal(reply.Reply, Assert.Single((await ReadAsync()).Asks).Reply);
    }

    [Fact]
    public async Task Api_WithoutAToken_IsChallenged()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, Generated.NewUserId().ToString());
        client.DefaultRequestHeaders.Add(IntegrationConstants.RoleHeader, AuthorizationPolicies.OperatorRole);

        var response = await client.GetAsync(Address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Api_UnlistedClient_IsForbidden()
    {
        using var client = Machine(Generated.NewLettersOnlyToken());

        var response = await client.GetAsync(Address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Api_MachineWithAnotherScope_IsForbidden()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(factory.FirstMachine, Generated.NewLettersOnlyToken());

        var response = await client.GetAsync(Address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Pages_WithAMachineToken_AreChallenged()
    {
        using var client = Machine(factory.FirstMachine);

        var response = await client.GetAsync("/sessions", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SessionPages_SignedInOperator_ShowTheSession()
    {
        using var machine = Machine(factory.FirstMachine);
        var question = SessionUploads.Question();
        await UploadAsync(machine, SessionUploads.Empty() with { Questions = [question] });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, Generated.NewUserId().ToString());
        client.DefaultRequestHeaders.Add(IntegrationConstants.RoleHeader, AuthorizationPolicies.OperatorRole);

        var list = await client.GetStringAsync("/sessions", TestContext.Current.CancellationToken);
        var page = await client.GetStringAsync($"/sessions/{_sessionId}", TestContext.Current.CancellationToken);

        Assert.Contains(DisplayMapper.ElementId(ElementIds.SessionRow, _sessionId), list, StringComparison.Ordinal);
        Assert.Contains(DisplayMapper.ElementId(ElementIds.QuestionSubmit, question.Id), page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrations_AlreadyApplied_ApplyNothing()
    {
        var applied = await MigrationRunner.ApplyAsync(factory.Services.GetRequiredService<NpgsqlDataSource>(), TestContext.Current.CancellationToken);

        Assert.Empty(applied);
    }

    private static async Task<OperatorChanges> ChangesAsync(HttpClient client, long after) =>
        await client.GetFromJsonAsync<OperatorChanges>(QueryHelpers.AddQueryString($"{SessionEndpoints.Route}{SessionEndpoints.ChangesSegment}", nameof(after), after.ToString(CultureInfo.InvariantCulture)), SessionUploads.Json, TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The machine was sent no changes.");

    private static async Task<IReadOnlyList<string>> SessionIdsAsync(HttpClient client) =>
        await client.GetFromJsonAsync<IReadOnlyList<string>>(SessionEndpoints.Route, TestContext.Current.CancellationToken) ?? [];

    private async Task LandAsync(HttpClient client, string commitId)
    {
        var response = await client.PutAsync($"{Address}{SessionEndpoints.CommitMessagesSegment}/{commitId}{SessionEndpoints.LandedSegment}", null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private HttpClient Machine(string clientId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(clientId, AuthorizationPolicies.SessionsScope);
        return client;
    }

    private async Task UploadAsync(HttpClient client, SessionUpload upload)
    {
        var response = await client.PutAsJsonAsync(Address, upload, SessionUploads.Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<SessionDetail> ReadAsync() =>
        await Operator.FindAsync(_sessionId, TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The session was not stored.");
}
