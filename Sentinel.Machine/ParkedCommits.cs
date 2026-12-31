namespace Sentinel.Machine;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

public sealed record ParkedCommits
{
    [AllowNull]
    public IReadOnlyList<ParkedCommit> CommitMessages { get => field; init => field = value ?? []; } = [];

    internal static IReadOnlyList<ParkedCommit> In(byte[] record) =>
        JsonSerializer.Deserialize<ParkedCommits>(record, JsonSerializerOptions.Web)?.CommitMessages ?? [];
}
