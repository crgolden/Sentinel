namespace Sentinel.RunResults;

public interface IMachineRunResultStore
{
    Task ReportAsync(string machineId, IReadOnlyList<RunResult> results, CancellationToken cancellationToken);
}
