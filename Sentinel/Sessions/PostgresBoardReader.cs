namespace Sentinel.Sessions;

using Npgsql;
using static Sentinel.PostgresCommands;

public sealed class PostgresBoardReader(NpgsqlDataSource dataSource) : IBoardReader
{
    public Task<IReadOnlyList<HeldClaim>> ClaimsAsync(CancellationToken cancellationToken) =>
        RowsAsync(BoardSql.HeldClaims, BoardRows.ToHeldClaim, cancellationToken);

    public Task<IReadOnlyList<SessionHandoff>> HandoffsAsync(CancellationToken cancellationToken) =>
        RowsAsync(BoardSql.Handoffs, BoardRows.ToHandoff, cancellationToken);

    public Task<IReadOnlyList<ListedReport>> ReportsAsync(CancellationToken cancellationToken) =>
        RowsAsync(BoardSql.Reports, BoardRows.ToListedReport, cancellationToken, Text(null), Text(null));

    public async Task<ListedReport?> FindReportAsync(string sessionId, string reportId, CancellationToken cancellationToken) =>
        (await RowsAsync(BoardSql.Reports, BoardRows.ToListedReport, cancellationToken, Text(sessionId), Text(reportId))).SingleOrDefault();

    public async Task<string?> ReportContentAsync(string sessionId, string reportId, CancellationToken cancellationToken) =>
        (await RowsAsync(BoardSql.ReportContent, BoardRows.ToContent, cancellationToken, Text(sessionId), Text(reportId))).SingleOrDefault();

    private async Task<IReadOnlyList<T>> RowsAsync<T>(string sql, Func<NpgsqlDataReader, T> map, CancellationToken cancellationToken, params NpgsqlParameter[] parameters)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, sql, map, cancellationToken, parameters);
    }
}
