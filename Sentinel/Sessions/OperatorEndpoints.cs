namespace Sentinel.Sessions;

using System.Data.Common;
using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Sentinel.Components;
using Sentinel.Components.Shared;

internal static class OperatorEndpoints
{
    internal const string AnswersSegment = "/answers";

    internal const string AsksSegment = "/asks";

    internal const string ReadSegment = "/asks/read";

    internal const string MarksSegment = "/commit-marks";

    internal const string MarksTakenBackSegment = "/commit-marks/taken-back";

    private const string Prefix = "operator/sessions/";

    private const string Route = $"/{Prefix}{{sessionId}}";

    private const string FormLineEnding = "\n";

    internal static string Address(string sessionId, string segment) => $"{Prefix}{Uri.EscapeDataString(sessionId)}{segment}";

    internal static IEndpointRouteBuilder MapOperatorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Route).RequireAuthorization(AuthorizationPolicies.Operator).WithMetadata(new SkipStatusCodePagesAttribute());
        group.MapPost(AnswersSegment, AnswerAsync);
        group.MapPost(AsksSegment, AskAsync);
        group.MapPost(ReadSegment, ReadAsync);
        group.MapPost(MarksSegment, MarkAsync);
        group.MapPost(MarksTakenBackSegment, TakeBackAsync);
        return app;
    }

    internal static async Task<IResult> AnswerAsync(string sessionId, [FromForm] AnswerForm form, ClaimsPrincipal user, IOperatorSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.OperatorId(user) is not { } operatorId)
        {
            return Results.Forbid();
        }

        if (ShownContent.Read<SessionQuestion>(form.Shown) is not { } question
            || !string.Equals(question.SessionId, sessionId, StringComparison.Ordinal)
            || IsNullOrWhiteSpace(form.Answer))
        {
            return Results.BadRequest();
        }

        return await SaveAsync(
            sessionId,
            UnsentText.Key(sessionId, question.Id),
            async () => await store.AnswerAsync(operatorId, question, Text(form.Answer), cancellationToken) ? OperatorOutcome.AnswerSent : OperatorOutcome.QuestionClosed);
    }

    internal static async Task<IResult> AskAsync(string sessionId, [FromForm] AskForm form, ClaimsPrincipal user, IOperatorSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.OperatorId(user) is not { } operatorId)
        {
            return Results.Forbid();
        }

        if (IsNullOrWhiteSpace(form.Question))
        {
            return Results.BadRequest();
        }

        return await SaveAsync(
            sessionId,
            UnsentText.Key(sessionId),
            async () =>
            {
                await store.AskAsync(operatorId, sessionId, form.AskId, Text(form.Question), cancellationToken);
                return OperatorOutcome.AskSent;
            });
    }

    internal static Task<IResult> ReadAsync(string sessionId, [FromForm] ReadForm form, IOperatorSessionStore store, CancellationToken cancellationToken) =>
        SaveAsync(
            sessionId,
            null,
            async () =>
            {
                await store.MarkReadAsync(sessionId, form.AskId, cancellationToken);
                return null;
            });

    internal static async Task<IResult> MarkAsync(string sessionId, [FromForm] CommitMarkForm form, ClaimsPrincipal user, IOperatorSessionStore store, CancellationToken cancellationToken)
    {
        if (AuthorizationPolicies.OperatorId(user) is not { } operatorId)
        {
            return Results.Forbid();
        }

        if (ShownContent.Read<string>(form.Shown) is not { } message)
        {
            return Results.BadRequest();
        }

        return await SaveAsync(
            sessionId,
            null,
            async () => await store.MarkCommittedAsync(operatorId, sessionId, form.CommitMessageId, message, cancellationToken) ? OperatorOutcome.CommitMarked : OperatorOutcome.CommitChanged);
    }

    internal static async Task<IResult> TakeBackAsync(string sessionId, [FromForm] CommitMarkForm form, IOperatorSessionStore store, CancellationToken cancellationToken)
    {
        if (ShownContent.Read<string>(form.Shown) is not { } message)
        {
            return Results.BadRequest();
        }

        return await SaveAsync(
            sessionId,
            null,
            async () => await store.TakeBackMarkAsync(sessionId, form.CommitMessageId, message, cancellationToken) ? OperatorOutcome.CommitMarkTakenBack : OperatorOutcome.CommitChanged);
    }

    private static string Text(string written) => written.ReplaceLineEndings(FormLineEnding).Trim();

    private static async Task<IResult> SaveAsync(string sessionId, string? unsentKey, Func<Task<OperatorOutcome?>> save)
    {
        try
        {
            var outcome = await save();
            return Return(sessionId, outcome, outcome is OperatorOutcome.AnswerSent or OperatorOutcome.AskSent ? unsentKey : null);
        }
        catch (DbException ex)
        {
            Activity.Current?.AddException(ex);
            return Return(sessionId, OperatorOutcome.NotSaved, null);
        }
    }

    private static IResult Return(string sessionId, OperatorOutcome? outcome, string? sentKey) =>
        Results.LocalRedirect($"{EndpointRoutes.Root}{PageRoutes.SessionAfter(sessionId, outcome, sentKey)}");
}
