namespace Sentinel.Investigations;

public interface IOperatorInvestigationStore
{
    Task<IReadOnlyList<ReportedInvestigation>> ListAsync(CancellationToken cancellationToken);

    Task<ReportedInvestigation?> FindAsync(string machineId, string id, CancellationToken cancellationToken);
}
