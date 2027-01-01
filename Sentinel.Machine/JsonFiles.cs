namespace Sentinel.Machine;

using System.Text.Json;

internal static class JsonFiles
{
    internal const string Extension = ".json";

    private const string TemporaryExtension = ".tmp";

    internal static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    internal static async Task<T?> ReadAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        await using var stream = Open(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonSerializerOptions.Web, cancellationToken);
    }

    internal static async Task WriteAsync<T>(string path, T content, bool overwrite, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException($"'{path}' names no folder.", nameof(path)));
        var temporary = $"{path}{TemporaryExtension}";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, content, JsonSerializerOptions.Web, cancellationToken);
        }

        File.Move(temporary, path, overwrite);
    }
}
