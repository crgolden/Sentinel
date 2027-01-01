namespace Sentinel.Sessions;

public interface IBoardReader
{
    Task<IReadOnlyList<HeldClaim>> ClaimsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SessionHandoff>> HandoffsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ListedReport>> ReportsAsync(CancellationToken cancellationToken);

    Task<ListedReport?> FindReportAsync(string sessionId, string reportId, CancellationToken cancellationToken);

    Task<string?> ReportContentAsync(string sessionId, string reportId, CancellationToken cancellationToken);
}
