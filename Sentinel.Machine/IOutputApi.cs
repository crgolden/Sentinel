namespace Sentinel.Machine;

public interface IOutputApi
{
    Task<string?> SendAsync(string output, CancellationToken cancellationToken);
}
