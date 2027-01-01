namespace Sentinel.Machine;

using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;

public sealed class SessionFiles(IOptions<SyncOptions> options) : ISessionFiles
{
    internal const string OperatorFolder = "operator";

    internal const string RestoreFolder = "restore";

    internal const string SyncFolder = "sync";

    internal const string ReportsFolder = "reports";

    internal const string ReportExtension = ".html";

    internal const string StateName = "state";

    internal const string StatusName = "status";

    private const string VersionFormat = "O";

    private readonly string _folder = Environment.ExpandEnvironmentVariables(options.Value.RecordsFolder);

    public IReadOnlyList<string> SessionIds() => Names(_folder);

    public IReadOnlyList<string> RestoreRequests() => Names(Path.Combine(_folder, RestoreFolder));

    public void CloseRestoreRequest(string sessionId) => File.Delete(Path.Combine(_folder, RestoreFolder, $"{sessionId}{JsonFiles.Extension}"));

    public Task<byte[]> ReadRecordAsync(string sessionId, CancellationToken cancellationToken) => ReadAsync(RecordPath(sessionId), cancellationToken);

    public IReadOnlyList<ReportFile> Reports()
    {
        var folder = new DirectoryInfo(Path.Combine(_folder, ReportsFolder));
        return folder.Exists
            ? [.. folder.EnumerateDirectories().SelectMany(session => session.EnumerateFiles($"*{ReportExtension}").Select(file => new ReportFile(session.Name, Path.GetFileNameWithoutExtension(file.Name), file.LastWriteTimeUtc.ToString(VersionFormat, CultureInfo.InvariantCulture))))]
            : [];
    }

    public Task<byte[]> ReadReportAsync(ReportFile report, CancellationToken cancellationToken) =>
        ReadAsync(Path.Combine(_folder, ReportsFolder, report.SessionId, $"{report.Id}{ReportExtension}"), cancellationToken);

    public Task RestoreRecordAsync(string sessionId, JsonElement content, CancellationToken cancellationToken) =>
        JsonFiles.WriteAsync(RecordPath(sessionId), content, false, cancellationToken);

    public async Task<OperatorFile> ReadOperatorAsync(string sessionId, CancellationToken cancellationToken) =>
        await JsonFiles.ReadAsync<OperatorFile>(OperatorPath(sessionId), cancellationToken) ?? OperatorFile.NothingYet;

    public Task WriteOperatorAsync(string sessionId, OperatorFile content, CancellationToken cancellationToken) =>
        JsonFiles.WriteAsync(OperatorPath(sessionId), content, true, cancellationToken);

    public async Task<SyncState> ReadStateAsync(CancellationToken cancellationToken) =>
        await JsonFiles.ReadAsync<SyncState>(SyncPath(StateName), cancellationToken) ?? SyncState.NeverSynced;

    public Task WriteStateAsync(SyncState state, CancellationToken cancellationToken) =>
        JsonFiles.WriteAsync(SyncPath(StateName), state, true, cancellationToken);

    public Task WriteStatusAsync(SyncStatus status, CancellationToken cancellationToken) =>
        JsonFiles.WriteAsync(SyncPath(StatusName), status, true, cancellationToken);

    internal static bool CanHold(string sessionId) => sessionId.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    internal static bool IsWrittenByTheAgent(string relativePath) =>
        relativePath.Split(Path.DirectorySeparatorChar) is not [OperatorFolder or SyncFolder, ..];

    private static async Task<byte[]> ReadAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = JsonFiles.Open(path);
        using var content = new MemoryStream();
        await stream.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }

    private static IReadOnlyList<string> Names(string folder) =>
        Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, $"*{JsonFiles.Extension}").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal)]
            : [];

    private string RecordPath(string sessionId) => Path.Combine(_folder, $"{sessionId}{JsonFiles.Extension}");

    private string OperatorPath(string sessionId) => Path.Combine(_folder, OperatorFolder, $"{sessionId}{JsonFiles.Extension}");

    private string SyncPath(string name) => Path.Combine(_folder, SyncFolder, $"{name}{JsonFiles.Extension}");
}
