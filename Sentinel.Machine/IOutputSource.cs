namespace Sentinel.Machine;

public interface IOutputSource
{
    Task<string> ReadAsync(CancellationToken cancellationToken);
}
