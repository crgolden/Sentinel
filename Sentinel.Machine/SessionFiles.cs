namespace Sentinel.Machine;

using System.Text.Json;
using Microsoft.Extensions.Options;

public sealed class SessionFiles(IOptions<SyncOptions> options) : ISessionFiles
{
    internal const string OperatorFolder = "operator";

    internal const string RestoreFolder = "restore";

    internal const string SyncFolder = "sync";

    internal const string StateName = "state";

    internal const string StatusName = "status";

    internal const string Extension = ".json";

    private const string TemporaryExtension = ".tmp";

    private readonly string _folder = Environment.ExpandEnvironmentVariables(options.Value.RecordsFolder);

    public IReadOnlyList<string> SessionIds() => Names(_folder);

    public IReadOnlyList<string> RestoreRequests() => Names(Path.Combine(_folder, RestoreFolder));

    public void CloseRestoreRequest(string sessionId) => File.Delete(Path.Combine(_folder, RestoreFolder, $"{sessionId}{Extension}"));

    public async Task<byte[]> ReadRecordAsync(string sessionId, CancellationToken cancellationToken)
    {
        await using var stream = Open(RecordPath(sessionId));
        using var content = new MemoryStream();
        await stream.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }

    public Task RestoreRecordAsync(string sessionId, JsonElement content, CancellationToken cancellationToken) =>
        WriteAsync(RecordPath(sessionId), content, false, cancellationToken);

    public async Task<OperatorFile> ReadOperatorAsync(string sessionId, CancellationToken cancellationToken) =>
        await ReadAsync<OperatorFile>(OperatorPath(sessionId), cancellationToken) ?? OperatorFile.NothingYet;

    public Task WriteOperatorAsync(string sessionId, OperatorFile content, CancellationToken cancellationToken) =>
        WriteAsync(OperatorPath(sessionId), content, true, cancellationToken);

    public async Task<SyncState> ReadStateAsync(CancellationToken cancellationToken) =>
        await ReadAsync<SyncState>(SyncPath(StateName), cancellationToken) ?? SyncState.NeverSynced;

    public Task WriteStateAsync(SyncState state, CancellationToken cancellationToken) =>
        WriteAsync(SyncPath(StateName), state, true, cancellationToken);

    public Task WriteStatusAsync(SyncStatus status, CancellationToken cancellationToken) =>
        WriteAsync(SyncPath(StatusName), status, true, cancellationToken);

    internal static bool CanHold(string sessionId) => sessionId.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    private static IReadOnlyList<string> Names(string folder) =>
        Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, $"*{Extension}").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal)]
            : [];

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static async Task<T?> ReadAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        await using var stream = Open(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonSerializerOptions.Web, cancellationToken);
    }

    private static async Task WriteAsync<T>(string path, T content, bool overwrite, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException($"'{path}' names no folder.", nameof(path)));
        var temporary = $"{path}{TemporaryExtension}";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, content, JsonSerializerOptions.Web, cancellationToken);
        }

        File.Move(temporary, path, overwrite);
    }

    private string RecordPath(string sessionId) => Path.Combine(_folder, $"{sessionId}{Extension}");

    private string OperatorPath(string sessionId) => Path.Combine(_folder, OperatorFolder, $"{sessionId}{Extension}");

    private string SyncPath(string name) => Path.Combine(_folder, SyncFolder, $"{name}{Extension}");
}
