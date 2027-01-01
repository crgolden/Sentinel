namespace Sentinel.Investigations;

public interface IMachineInvestigationStore
{
    Task ReportAsync(string machineId, IReadOnlyList<Investigation> investigations, CancellationToken cancellationToken);
}
