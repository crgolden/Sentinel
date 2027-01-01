namespace Sentinel.Machine;

using System.Text.Json;

public interface ISessionFiles
{
    IReadOnlyList<string> SessionIds();

    IReadOnlyList<string> RestoreRequests();

    void CloseRestoreRequest(string sessionId);

    Task<byte[]> ReadRecordAsync(string sessionId, CancellationToken cancellationToken);

    Task RestoreRecordAsync(string sessionId, JsonElement content, CancellationToken cancellationToken);

    IReadOnlyList<ReportFile> Reports();

    Task<byte[]> ReadReportAsync(ReportFile report, CancellationToken cancellationToken);

    Task<OperatorFile> ReadOperatorAsync(string sessionId, CancellationToken cancellationToken);

    Task WriteOperatorAsync(string sessionId, OperatorFile content, CancellationToken cancellationToken);

    Task<SyncState> ReadStateAsync(CancellationToken cancellationToken);

    Task WriteStateAsync(SyncState state, CancellationToken cancellationToken);

    Task WriteStatusAsync(SyncStatus status, CancellationToken cancellationToken);
}
