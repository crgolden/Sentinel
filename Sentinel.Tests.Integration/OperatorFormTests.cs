namespace Sentinel.Tests.Integration;

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Components;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Integration.TestSupport;

[Collection(IntegrationConstants.CollectionName)]
[Trait("Category", "Integration")]
public sealed class OperatorFormTests(SentinelWebApplicationFactory factory)
{
    private readonly string _sessionId = Generated.NewUserId().ToString();
    private readonly string _operatorId = Generated.NewUserId().ToString();

    [Fact]
    public async Task Answer_PostedFromThePage_IsSavedWithItsLineBreaks()
    {
        var question = SessionUploads.Question() with { Context = $"{Generated.NewText()}{IntegrationConstants.StoredLineEnding}{Generated.NewText()}" };
        await UploadAsync(SessionUploads.Empty() with { Questions = [question] });
        using var client = Operator();
        var page = await PageAsync(client);
        var (first, second) = (Generated.NewText(), Generated.NewText());

        var response = await PostAsync(client, page, OperatorEndpoints.AnswersSegment, (nameof(AnswerForm.Shown), Field(page, nameof(AnswerForm.Shown))), (nameof(AnswerForm.Answer), $"{first}{IntegrationConstants.BrowserLineEnding}{second}"));

        AssertReturns(response, OperatorOutcome.AnswerSent, UnsentText.Key(_sessionId, question.Id));
        Assert.Equal($"{first}{IntegrationConstants.StoredLineEnding}{second}", Assert.Single((await ReadAsync()).Questions).Answer);
    }

    [Fact]
    public async Task Ask_PostedTwice_IsSavedOnce()
    {
        await UploadAsync(SessionUploads.Empty());
        using var client = Operator();
        var page = await PageAsync(client);
        (string Name, string Value)[] fields = [(nameof(AskForm.AskId), Field(page, nameof(AskForm.AskId))), (nameof(AskForm.Question), Generated.NewMessageText())];

        await PostAsync(client, page, OperatorEndpoints.AsksSegment, fields);
        var again = await PostAsync(client, page, OperatorEndpoints.AsksSegment, fields);

        AssertReturns(again, OperatorOutcome.AskSent, UnsentText.Key(_sessionId));
        Assert.Single((await ReadAsync()).Asks);
    }

    [Fact]
    public async Task Reply_MarkedReadFromThePage_IsRead()
    {
        var ask = new ChatAsk(Generated.NewUserId(), Generated.NewMessageText(), Generated.NewUtcTimestamp(), Generated.NewMessageText(), Generated.NewUtcTimestamp());
        await UploadAsync(SessionUploads.Empty() with { ChatAsks = [ask] });
        using var client = Operator();

        var response = await PostAsync(client, await PageAsync(client), OperatorEndpoints.ReadSegment, (nameof(ReadForm.AskId), ask.Id.ToString()));

        AssertReturns(response, null, null);
        Assert.NotNull(Assert.Single((await ReadAsync()).Asks).ReadAt);
    }

    [Fact]
    public async Task Commit_MarkedAndTakenBackFromThePage_IsMarkedNoMore()
    {
        var commit = SessionUploads.CommitMessage();
        await UploadAsync(SessionUploads.Empty() with { CommitMessages = [commit] });
        using var client = Operator();
        var page = await PageAsync(client);
        (string Name, string Value)[] fields = [(nameof(CommitMarkForm.CommitMessageId), commit.Id), (nameof(CommitMarkForm.Shown), Field(page, nameof(CommitMarkForm.Shown)))];

        var marked = await PostAsync(client, page, OperatorEndpoints.MarksSegment, fields);
        var whileMarked = Assert.Single((await ReadAsync()).CommitMessages);
        var takenBack = await PostAsync(client, page, OperatorEndpoints.MarksTakenBackSegment, fields);

        AssertReturns(marked, OperatorOutcome.CommitMarked, null);
        AssertReturns(takenBack, OperatorOutcome.CommitMarkTakenBack, null);
        Assert.NotNull(whileMarked.MarkedAt);
        Assert.Null(Assert.Single((await ReadAsync()).CommitMessages).MarkedAt);
    }

    [Fact]
    public async Task Post_WithoutThePagesToken_IsRefused()
    {
        await UploadAsync(SessionUploads.Empty());
        using var client = Operator();
        using var content = new FormUrlEncodedContent([KeyValuePair.Create(nameof(AskForm.AskId), Generated.NewUserId().ToString()), KeyValuePair.Create(nameof(AskForm.Question), Generated.NewMessageText())]);

        var response = await client.PostAsync(Address(OperatorEndpoints.AsksSegment), content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await ReadAsync()).Asks);
    }

    [Fact]
    public async Task Post_WithAMachineToken_IsChallenged()
    {
        await UploadAsync(SessionUploads.Empty());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(factory.FirstMachine, AuthorizationPolicies.SessionsScope);
        using var content = new FormUrlEncodedContent([KeyValuePair.Create(nameof(AskForm.AskId), Generated.NewUserId().ToString()), KeyValuePair.Create(nameof(AskForm.Question), Generated.NewMessageText())]);

        var response = await client.PostAsync(Address(OperatorEndpoints.AsksSegment), content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty((await ReadAsync()).Asks);
    }

    private static string Field(string page, string name) =>
        WebUtility.HtmlDecode(Regex.Match(page, string.Format(CultureInfo.InvariantCulture, IntegrationConstants.FormFieldPattern, name), RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking).Groups[name].Value);

    private string Address(string segment) => $"{EndpointRoutes.Root}{OperatorEndpoints.Address(_sessionId, segment)}";

    private void AssertReturns(HttpResponseMessage response, OperatorOutcome? outcome, string? sentKey)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"{EndpointRoutes.Root}{PageRoutes.SessionAfter(_sessionId, outcome, sentKey)}", response.Headers.Location?.OriginalString);
    }

    private HttpClient Operator()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(IntegrationConstants.OperatorHeader, _operatorId);
        client.DefaultRequestHeaders.Add(IntegrationConstants.RoleHeader, AuthorizationPolicies.OperatorRole);
        return client;
    }

    private Task<string> PageAsync(HttpClient client) =>
        client.GetStringAsync($"{EndpointRoutes.Root}{PageRoutes.Session(_sessionId)}", TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> PostAsync(HttpClient client, string page, string segment, params (string Name, string Value)[] fields)
    {
        using var content = new FormUrlEncodedContent(
            fields.Append((Name: IntegrationConstants.AntiforgeryField, Value: Field(page, IntegrationConstants.AntiforgeryField))).Select(field => KeyValuePair.Create(field.Name, field.Value)));
        return await client.PostAsync(Address(segment), content, TestContext.Current.CancellationToken);
    }

    private Task UploadAsync(SessionUpload upload) =>
        factory.Services.GetRequiredService<IMachineSessionStore>().UploadAsync(factory.FirstMachine, _sessionId, upload, TestContext.Current.CancellationToken);

    private async Task<SessionDetail> ReadAsync() =>
        await factory.Services.GetRequiredService<IOperatorSessionStore>().FindAsync(_sessionId, TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The session was not stored.");
}
