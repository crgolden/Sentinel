namespace Sentinel.Machine;

public interface ICommandApi
{
    Task<TakenCommand?> TakeAsync(CancellationToken cancellationToken);

    Task ReportAsync(Guid commandId, CommandReport report, CancellationToken cancellationToken);
}
