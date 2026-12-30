namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StoredSession(SessionUpload Record, IReadOnlyList<SessionQuestion> Answered, IReadOnlyList<SessionAsk> Asked)
{
    internal static StoredSession Of(SessionDetail session) => new(
        new SessionUpload(session.Summary.Goal, session.Summary.StartedAt, session.Summary.LastSeenAt, session.Summary.EndedAt)
        {
            Questions = [.. session.Questions.Select(ToUpload)],
            Items = session.Items,
            Replies = [.. session.Asks.SelectMany(ToReplies)],
            Log = session.Log,
            CommitMessages = session.CommitMessages,
        },
        [.. session.Questions.Where(question => question.AnsweredAt is not null)],
        session.Asks);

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

    private static IEnumerable<AskReply> ToReplies(SessionAsk ask)
    {
        if (ask is { Reply: { } reply, RepliedAt: { } repliedAt })
        {
            yield return new AskReply(ask.Id, reply, repliedAt);
        }
    }
}
