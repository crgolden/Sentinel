namespace Sentinel.Sessions;

public interface IOperatorSessionStore : ISessionReader
{
    Task<bool> AnswerAsync(Guid operatorId, string sessionId, string questionId, string answer, CancellationToken cancellationToken);

    Task AskAsync(Guid operatorId, string sessionId, string question, CancellationToken cancellationToken);
}
