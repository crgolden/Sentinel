namespace Sentinel.Sessions;

public interface IMachineSessionStore
{
    Task CheckInAsync(string machineId, string? problems, CancellationToken cancellationToken);

    Task<SessionDetail?> FindAsync(string machineId, string sessionId, CancellationToken cancellationToken);

    Task MoveAsync(string machineId, string sessionId, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> SessionIdsAsync(string machineId, CancellationToken cancellationToken);

    Task UploadAsync(string machineId, string sessionId, SessionUpload upload, CancellationToken cancellationToken);

    Task ReportStatesAsync(string machineId, IReadOnlyList<SessionState> states, CancellationToken cancellationToken);

    Task LandAsync(string machineId, string sessionId, string commitMessageId, CancellationToken cancellationToken);

    Task<bool> SaveReportContentAsync(string machineId, string sessionId, string reportId, string content, CancellationToken cancellationToken);

    Task<OperatorChanges> ChangesAsync(string machineId, long after, CancellationToken cancellationToken);

    Task<TakenCommand?> TakeCommandAsync(string machineId, CancellationToken cancellationToken);

    Task CompleteCommandAsync(string machineId, Guid commandId, CommandReport report, CancellationToken cancellationToken);
}
