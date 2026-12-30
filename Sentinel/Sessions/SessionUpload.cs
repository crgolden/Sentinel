namespace Sentinel.Sessions;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SessionUpload(string? Goal, DateTimeOffset StartedAt, DateTimeOffset LastSeenAt, DateTimeOffset? EndedAt)
{
    [AllowNull]
    public IReadOnlyList<QuestionUpload> Questions { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<SessionItem> Items { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<AskReply> Replies { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<LogEntry> Log { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<CommitMessage> CommitMessages { get => field; init => field = value ?? []; } = [];
}
