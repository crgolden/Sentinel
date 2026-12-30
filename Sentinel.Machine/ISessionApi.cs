namespace Sentinel.Machine;

public interface ISessionApi
{
    Task<string?> UploadAsync(string sessionId, byte[] content, CancellationToken cancellationToken);

    Task<StoredSession?> FindAsync(string sessionId, CancellationToken cancellationToken);

    Task<OperatorChanges> ChangesAsync(long after, CancellationToken cancellationToken);
}
