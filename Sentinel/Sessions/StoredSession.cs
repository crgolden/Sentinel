namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StoredSession(SessionUpload Record, IReadOnlyList<SessionQuestion> Answered, IReadOnlyList<SessionAsk> Asked)
{
    public IReadOnlyList<SessionHandoff> Handoffs { get; init; } = [];

    internal static StoredSession Of(SessionDetail session) => new(
        new SessionUpload(session.Summary.Goal, session.Summary.StartedAt, session.Summary.LastSeenAt, session.Summary.EndedAt)
        {
            GoalAskedAt = session.Summary.GoalAskedAt,
            ChatAsks = [.. session.Asks.Where(ask => ask.Source == AskSource.Chat).SelectMany(ToChatAsks)],
            Questions = [.. session.Questions.Select(ToUpload)],
            Items = session.Items,
            Replies = [.. session.Asks.Where(ask => ask.Source == AskSource.Page).SelectMany(ToReplies)],
            Log = session.Log,
            CommitMessages = session.CommitMessages,
            Claims = session.Claims,
            Handoffs = [.. session.Handoffs.Where(handoff => string.Equals(handoff.SessionId, session.Summary.Id, StringComparison.Ordinal)).Select(ToUpload)],
            Taken = [.. session.Handoffs.Where(handoff => string.Equals(handoff.ToSessionId, session.Summary.Id, StringComparison.Ordinal)).SelectMany(ToReceipts)],
            Reports = session.Reports,
            Permissions = [.. session.Permissions.Select(ToUpload)],
        },
        [.. session.Questions.Where(question => question.AnsweredAt is not null)],
        [.. session.Asks.Where(ask => ask.Source == AskSource.Page)])
    {
        Handoffs = session.Handoffs,
    };

    private static QuestionUpload ToUpload(SessionQuestion question) => new(
        question.Id,
        question.Question,
        question.Context,
        question.Recommendation,
        question.Authority,
        question.AskedAt,
        question.WithdrawnAt,
        question.WithdrawnReason)
    {
        Options = question.Options,
    };

    private static HandoffUpload ToUpload(SessionHandoff handoff) => new(handoff.Id, handoff.ToSessionId, handoff.Summary, handoff.Detail, handoff.HandedAt);

    private static PermissionUpload ToUpload(SessionPermission permission) => new(permission.Id, permission.Tool, permission.Detail, permission.RequestedAt, permission.ClosedAt);

    private static IEnumerable<HandoffReceipt> ToReceipts(SessionHandoff handoff)
    {
        if (handoff is { Outcome: { } outcome, TakenAt: { } takenAt })
        {
            yield return new HandoffReceipt(handoff.SessionId, handoff.Id, outcome, takenAt);
        }
    }

    private static IEnumerable<ChatAsk> ToChatAsks(SessionAsk ask)
    {
        if (ask is { Reply: { } reply, RepliedAt: { } repliedAt })
        {
            yield return new ChatAsk(ask.Id, ask.Question, ask.AskedAt, reply, repliedAt);
        }
    }

    private static IEnumerable<AskReply> ToReplies(SessionAsk ask)
    {
        if (ask is { Reply: { } reply, RepliedAt: { } repliedAt })
        {
            yield return new AskReply(ask.Id, reply, repliedAt);
        }
    }
}
