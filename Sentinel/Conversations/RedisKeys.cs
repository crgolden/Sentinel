namespace Sentinel.Conversations;

using Sentinel.Feeds;

public static class RedisKeys
{
    public const string Prefix = "sentinel:";

    public const string ActiveRuns = Prefix + "runs:active";

    public const string Audit = Prefix + "audit";

    public const string FeedsSegment = "feeds";

    public const string ConversationsPrefix = Prefix + "conversations:";

    public const string TranscriptSuffix = ":transcript";

    public const string SessionSuffix = ":session";

    public const string RunSuffix = ":run";

    public const string ApprovalsPrefix = Prefix + "approvals:";

    public static string Transcript(ConversationKey key) => $"{ConversationsPrefix}{key}{TranscriptSuffix}";

    public static string Session(ConversationKey key) => $"{ConversationsPrefix}{key}{SessionSuffix}";

    public static string Run(ConversationKey key) => $"{ConversationsPrefix}{key}{RunSuffix}";

    public static string Approvals(Guid operatorId) => $"{ApprovalsPrefix}{operatorId:N}";

    public static string Feed(string listenerId, FeedKind kind) => $"{Prefix}{FeedsSegment}:{listenerId}:{FeedSegment(kind)}";

    public static string FeedSegment(FeedKind kind) => kind.ToString().ToLowerInvariant();
}
