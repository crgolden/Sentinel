namespace Sentinel.Machine;

public interface ISessionApi
{
    Task CheckInAsync(MachineReport report, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> SessionIdsAsync(CancellationToken cancellationToken);

    Task<string?> UploadAsync(string sessionId, byte[] content, CancellationToken cancellationToken);

    Task<SentReport?> SendReportAsync(ReportFile report, byte[] content, CancellationToken cancellationToken);

    Task LandAsync(string sessionId, string commitMessageId, CancellationToken cancellationToken);

    Task MoveHereAsync(string sessionId, CancellationToken cancellationToken);

    Task<StoredSession?> FindAsync(string sessionId, CancellationToken cancellationToken);

    Task<OperatorChanges> ChangesAsync(long after, CancellationToken cancellationToken);

    IAsyncEnumerable<string> ActivityAsync(CancellationToken cancellationToken);
}
