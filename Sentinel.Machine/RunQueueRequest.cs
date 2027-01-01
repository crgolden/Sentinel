namespace Sentinel.Machine;

public sealed record RunQueueRequest(RunQueueActionKind Kind, string? SessionId, string? Repository, DateTimeOffset? HeadSince)
{
    internal static RunQueueRequest List { get; } = new(RunQueueActionKind.List, null, null, null);

    internal bool IsComplete => Kind switch
    {
        RunQueueActionKind.Join => !string.IsNullOrWhiteSpace(SessionId) && !string.IsNullOrWhiteSpace(Repository),
        RunQueueActionKind.Leave => !string.IsNullOrWhiteSpace(SessionId),
        RunQueueActionKind.Expire => !string.IsNullOrWhiteSpace(SessionId) && HeadSince.HasValue,
        RunQueueActionKind.Start => !string.IsNullOrWhiteSpace(Repository),
        _ => true,
    };

    internal RunQueueAction ToAction(DateTimeOffset at) => new(Kind, SessionId, Repository, HeadSince, at);
}
