namespace Sentinel.Machine;

public interface ISessionApi
{
    Task<IReadOnlyList<string>> SessionIdsAsync(CancellationToken cancellationToken);

    Task<string?> UploadAsync(string sessionId, byte[] content, CancellationToken cancellationToken);

    Task LandAsync(string sessionId, string commitMessageId, CancellationToken cancellationToken);

    Task<StoredSession?> FindAsync(string sessionId, CancellationToken cancellationToken);

    Task<OperatorChanges> ChangesAsync(long after, CancellationToken cancellationToken);

    IAsyncEnumerable<string> ActivityAsync(CancellationToken cancellationToken);
}
