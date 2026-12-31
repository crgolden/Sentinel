namespace Sentinel.Tests.Integration.TestSupport;

using Sentinel.Machine;

internal sealed class PushedCommits : ICommitHistory
{
    internal HashSet<string> Messages { get; } = new(StringComparer.Ordinal);

    public Task<bool> OnOriginAsync(string checkout, string message, DateTimeOffset since, CancellationToken cancellationToken) =>
        Task.FromResult(Messages.Contains(message));
}
