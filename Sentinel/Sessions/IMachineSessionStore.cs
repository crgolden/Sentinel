namespace Sentinel.Sessions;

public interface IMachineSessionStore : ISessionReader
{
    Task UploadAsync(string machineId, string sessionId, SessionUpload upload, CancellationToken cancellationToken);

    Task<OperatorChanges> ChangesAsync(string machineId, long after, CancellationToken cancellationToken);
}
