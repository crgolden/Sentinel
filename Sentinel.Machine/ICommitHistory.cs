namespace Sentinel.Machine;

public interface ICommitHistory
{
    Task<bool> OnOriginAsync(string checkout, string message, DateTimeOffset since, CancellationToken cancellationToken);
}
