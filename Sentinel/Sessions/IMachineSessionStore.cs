namespace Sentinel.Sessions;

public interface IMachineSessionStore : ISessionReader
{
    Task<IReadOnlyList<string>> SessionIdsAsync(string machineId, CancellationToken cancellationToken);

    Task UploadAsync(string machineId, string sessionId, SessionUpload upload, CancellationToken cancellationToken);

    Task LandAsync(string machineId, string sessionId, string commitMessageId, CancellationToken cancellationToken);

    Task<OperatorChanges> ChangesAsync(string machineId, long after, CancellationToken cancellationToken);
}
