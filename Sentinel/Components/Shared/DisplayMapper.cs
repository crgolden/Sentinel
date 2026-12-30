namespace Sentinel.Components.Shared;

using System.Globalization;
using Sentinel.Approvals;
using Sentinel.Conversations;
using Sentinel.Feeds;
using Sentinel.Listeners;
using Sentinel.Sessions;

public static class DisplayMapper
{
    public const string Success = "bg-success";

    public const string Danger = "bg-danger";

    public const string Warning = "bg-warning text-dark";

    public const string Neutral = "bg-secondary";

    public const string Info = "bg-info text-dark";

    public const string BorderPrimary = "border-primary";

    public const string BorderSuccess = "border-success";

    public const string BorderDanger = "border-danger";

    public const string BorderWarning = "border-warning";

    public const string BorderNeutral = "border-secondary";

    public const string EntryDanger = "list-group-item-danger";

    public const string EntryWarning = "list-group-item-warning";

    public const string EntryInfo = "list-group-item-info";

    public const string EntryLight = "list-group-item-light";

    public const string EntryPrimary = "list-group-item-primary";

    public const string EntryDefault = "list-group-item";

    public const string TimestampFormat = "yyyy-MM-dd HH:mm:ss 'UTC'";

    public const string NeverTimestamp = "Never";

    public const string OnlineLabel = "Online";

    public const string OfflineLabel = "Offline";

    public const string MisconfiguredLabel = "Misconfigured";

    public const string CheckingLabel = "Checking";

    public const string UnreachableProblem = "The agent card could not be fetched.";

    public const string NoInterfacesProblem = "The agent card lists no interfaces.";

    public const string InsecureInterfaceProblem = "The agent card lists an interface that is not https.";

    public const string ForeignOriginProblem = "The agent card points outside the configured address.";

    public const string NoProblem = "No problem reported.";

    public const string RunningLabel = "Running";

    public const string AwaitingApprovalLabel = "Awaiting approval";

    public const string CompletedLabel = "Completed";

    public const string FailedLabel = "Failed";

    public const string InterruptedLabel = "Interrupted";

    public const string CanceledLabel = "Canceled";

    public const string AnswerSentMessage = "Answer sent.";

    public const string QuestionClosedMessage = "That question was already closed, so nothing was sent.";

    public const string CommittedLabel = "Committed";

    public const string CommitReadyLabel = "Ready";

    public const string CommitNotReadyLabel = "Not ready";

    public const string OperatorRoleLabel = "You";

    public const string AgentRoleLabel = "Agent";

    public const string SentinelRoleLabel = "Sentinel";

    public static string BadgeClass(ListenerState state) => state switch
    {
        ListenerState.Online => Success,
        ListenerState.Offline => Danger,
        ListenerState.Misconfigured => Warning,
        _ => Neutral,
    };

    public static string BadgeClass(ListenerHealth health) => health switch
    {
        ListenerHealth.Healthy => Success,
        ListenerHealth.Degraded => Warning,
        _ => Danger,
    };

    public static string BadgeClass(RunState state) => state switch
    {
        RunState.Running => Info,
        RunState.AwaitingApproval => Warning,
        RunState.Completed => Success,
        RunState.Failed => Danger,
        _ => Neutral,
    };

    public static string BadgeClass(ApprovalRisk risk) => risk == ApprovalRisk.High ? Danger : Warning;

    public static string BadgeClass(ItemState state) => state switch
    {
        ItemState.Open => Warning,
        ItemState.Done => Success,
        _ => Neutral,
    };

    public static string BadgeClass(CommitMessage commit) => commit is { Ready: true, LandedAt: null } ? Success : Neutral;

    public static string BorderClass(ListenerSnapshot snapshot) => snapshot switch
    {
        { Definition.Kind: ListenerKind.Caretaker } => BorderPrimary,
        { State: ListenerState.Online } => BorderSuccess,
        { State: ListenerState.Offline } => BorderDanger,
        { State: ListenerState.Misconfigured } => BorderWarning,
        _ => BorderNeutral,
    };

    public static string EntryClass(TranscriptEntry entry) => entry.Kind switch
    {
        TranscriptEntryKind.Error => EntryDanger,
        TranscriptEntryKind.ApprovalRequested => EntryWarning,
        TranscriptEntryKind.ApprovalDecided => EntryInfo,
        TranscriptEntryKind.Status => EntryLight,
        _ => entry.Role == TranscriptRole.Operator ? EntryPrimary : EntryDefault,
    };

    public static string Label(ListenerState state) => state switch
    {
        ListenerState.Online => OnlineLabel,
        ListenerState.Offline => OfflineLabel,
        ListenerState.Misconfigured => MisconfiguredLabel,
        _ => CheckingLabel,
    };

    public static string Label(ListenerProblem problem) => problem switch
    {
        ListenerProblem.Unreachable => UnreachableProblem,
        ListenerProblem.NoInterfaces => NoInterfacesProblem,
        ListenerProblem.InsecureInterface => InsecureInterfaceProblem,
        ListenerProblem.ForeignOrigin => ForeignOriginProblem,
        _ => NoProblem,
    };

    public static string Label(RunState state) => state switch
    {
        RunState.Running => RunningLabel,
        RunState.AwaitingApproval => AwaitingApprovalLabel,
        RunState.Completed => CompletedLabel,
        RunState.Failed => FailedLabel,
        RunState.Interrupted => InterruptedLabel,
        _ => CanceledLabel,
    };

    public static string Label(TranscriptRole role) => role switch
    {
        TranscriptRole.Operator => OperatorRoleLabel,
        TranscriptRole.Agent => AgentRoleLabel,
        _ => SentinelRoleLabel,
    };

    public static string Label(CommitMessage commit) => commit switch
    {
        { LandedAt: not null } => CommittedLabel,
        { Ready: true } => CommitReadyLabel,
        _ => CommitNotReadyLabel,
    };

    public static string Timestamp(DateTimeOffset? at) =>
        at is { } value ? value.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture) : NeverTimestamp;

    public static string ElementId(string prefix, Guid id) => $"{prefix}-{id:N}";

    public static string ElementId(string prefix, string id) => $"{prefix}-{id}";

    public static string ElementId(string prefix, int index) => $"{prefix}-{index.ToString(CultureInfo.InvariantCulture)}";
}
