namespace Sentinel.Sessions;

public interface ISessionReader
{
    Task<IReadOnlyList<SessionSummary>> ListAsync(CancellationToken cancellationToken);

    Task<SessionDetail?> FindAsync(string sessionId, CancellationToken cancellationToken);
}
