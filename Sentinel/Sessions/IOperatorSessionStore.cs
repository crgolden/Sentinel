namespace Sentinel.Sessions;

public interface IOperatorSessionStore
{
    Task<IReadOnlyList<SessionSummary>> ListAsync(CancellationToken cancellationToken);

    Task<SessionDetail?> FindAsync(string sessionId, CancellationToken cancellationToken);

    Task<bool> AnswerAsync(Guid operatorId, SessionQuestion question, string answer, CancellationToken cancellationToken);

    Task<bool> DecideAsync(Guid operatorId, SessionPermission permission, PermissionDecision decision, CancellationToken cancellationToken);

    Task AskAsync(Guid operatorId, string sessionId, Guid askId, string question, CancellationToken cancellationToken);

    Task<bool> MarkCommittedAsync(Guid operatorId, string sessionId, string commitMessageId, string message, CancellationToken cancellationToken);

    Task<bool> TakeBackMarkAsync(string sessionId, string commitMessageId, string message, CancellationToken cancellationToken);

    Task MarkReadAsync(string sessionId, Guid askId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MachineStatus>> MachinesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SessionCommand>> CommandsAsync(CancellationToken cancellationToken);

    Task<bool> CancelCommandAsync(Guid operatorId, Guid commandId, CancellationToken cancellationToken);

    Task StartAsync(Guid operatorId, string machineId, string message, CancellationToken cancellationToken);

    Task<bool> ResumeAsync(Guid operatorId, string sessionId, string message, CancellationToken cancellationToken);

    Task<bool> StopAsync(Guid operatorId, string sessionId, CancellationToken cancellationToken);
}
