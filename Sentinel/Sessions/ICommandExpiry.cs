namespace Sentinel.Sessions;

public interface ICommandExpiry
{
    Task ExpireCommandsAsync(CancellationToken cancellationToken);
}
