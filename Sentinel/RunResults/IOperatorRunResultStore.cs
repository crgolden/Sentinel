namespace Sentinel.RunResults;

public interface IOperatorRunResultStore
{
    Task<IReadOnlyList<ReportedRun>> LatestAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ReportedRun>> HistoryAsync(string repository, CancellationToken cancellationToken);
}
