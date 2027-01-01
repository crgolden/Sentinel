namespace Sentinel.Components.Shared;

using System.Globalization;
using Sentinel.Approvals;
using Sentinel.Conversations;
using Sentinel.Feeds;
using Sentinel.Investigations;
using Sentinel.Listeners;
using Sentinel.RunResults;
using Sentinel.Sessions;

public static class DisplayMapper
{
    public const string Success = "text-done";

    public const string Danger = "text-critical";

    public const string Warning = "text-wait";

    public const string Neutral = "text-muted";

    public const string Info = "text-info";

    public const string BorderPrimary = "border-l-info";

    public const string BorderSuccess = "border-l-done";

    public const string BorderDanger = "border-l-critical";

    public const string BorderWarning = "border-l-wait";

    public const string BorderNeutral = "border-l-muted";

    public const string EntryDanger = "border-l-critical";

    public const string EntryWarning = "border-l-wait";

    public const string EntryInfo = "border-l-info";

    public const string EntryLight = "border-l-muted";

    public const string EntryPrimary = "border-l-accent";

    public const string EntryDefault = "border-l-rule";

    public const string TimestampFormat = "yyyy-MM-dd HH:mm:ss 'UTC'";

    public const string MachineTimestampFormat = "O";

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

    public const string SessionLabel = "Session";

    public const string AnswerSentMessage = "Answer sent.";

    public const string AskSentMessage = "Sent. The session replies here.";

    public const string NotSavedMessage = "Not saved. Try again.";

    public const string QuestionClosedMessage = "That question was closed or changed meanwhile, so nothing was sent.";

    public const string PermissionDecidedMessage = "Decision sent.";

    public const string PermissionClosedMessage = "That request was answered or changed meanwhile, so nothing was sent.";

    public const string CommitMarkedMessage = "Marked committed. The session is told.";

    public const string CommitMarkTakenBackMessage = "Mark taken back. The session is told.";

    public const string CommitChangedMessage = "That message has changed since this page showed it, so nothing was sent.";

    public const string CopiedMessage = "Copied.";

    public const string CopyFailedMessage = "The browser refused: select the text above to copy it.";

    public const string CommandSentMessage = "Command sent to the machine.";

    public const string CommandNotSentMessage = "Nothing was sent: the session has changed, or a command for it is still under way.";

    public const string CommandCanceledMessage = "Command canceled.";

    public const string CommandNotCanceledMessage = "Nothing was canceled: the machine has already taken that command, or it is over.";

    public const string DoneLabel = "Done";

    public const string RefusedLabel = "Refused";

    public const string ExpiredLabel = "Expired";

    public const string ToolLabel = "Tool";

    public const string CommittedLabel = "Committed";

    public const string MarkedCommittedLabel = "Marked committed";

    public const string CommitReadyLabel = "Ready";

    public const string CommitNotReadyLabel = "Not ready";

    public const string CurrentLabel = "Current";

    public const string OutdatedLabel = "Outdated";

    public const string StoppedLabel = "Stopped";

    public const string DriftedLabel = "Changed while running";

    public const string SupersededLabel = "Superseded";

    public const string LandedLabel = "Landed";

    public const string WaitingLabel = "Waiting";

    public const string TakenLabel = "Taken";

    public const string OpenLabel = "Open";

    public const string DiagnosedLabel = "Diagnosed";

    public const string FixDraftedLabel = "Fix drafted";

    public const string FixLandedLabel = "Fix landed";

    public const string FixDeployedLabel = "Fix deployed";

    public const string ValidatedLabel = "Validated";

    public const string ClosedLabel = "Closed";

    public const string UntestedLabel = "Not tested";

    public const string ChangedLabel = "Changed since its test";

    public const string ReleasedLabel = "Released";

    public const string UndraftedLabel = "Edits outside a draft";

    public const string NoEditsLabel = "No edits";

    public const string OperatorRoleLabel = "You";

    public const string AgentRoleLabel = "Agent";

    public const string SentinelRoleLabel = "Sentinel";

    public const string AskedHereLabel = "Asked here";

    public const string AskedInChatLabel = "Asked in chat";

    public const string ActiveLabel = "Active";

    public const string QuietLabel = "Quiet";

    public const string EndedLabel = "Ended";

    public const string NoGateCoverage = "Gate: no gate covers these files.";

    public const string ReadyToCommit = "Ready to commit.";

    public const string NotReadyToCommit = "Not ready to commit:";

    public const string GateRunningReason = "a gate is running on this checkout.";

    public const string NoReasonGiven = "the session gave no reason.";

    public const string EvidenceLabel = "Evidence:";

    public const string OpenItemsFormat = "{0} still open. Open ones come first.";

    public const string CurrentCoverageFormat = "Gate: {0}, covering {1}.";

    public const string OutdatedCoverageFormat = "Gate: UNGATED. The state is {0}, and the gate covers {1}.";

    public const string CoveredFilesFormat = "{0} of its {1} file(s)";

    public const string UncountedFiles = "these files";

    public static readonly TimeSpan ActiveWindow = TimeSpan.FromMinutes(90);

    public static string? Message(string? outcome) => outcome switch
    {
        nameof(OperatorOutcome.AnswerSent) => AnswerSentMessage,
        nameof(OperatorOutcome.QuestionClosed) => QuestionClosedMessage,
        nameof(OperatorOutcome.AskSent) => AskSentMessage,
        nameof(OperatorOutcome.CommitMarked) => CommitMarkedMessage,
        nameof(OperatorOutcome.CommitMarkTakenBack) => CommitMarkTakenBackMessage,
        nameof(OperatorOutcome.CommitChanged) => CommitChangedMessage,
        nameof(OperatorOutcome.NotSaved) => NotSavedMessage,
        _ => null,
    };

    public static string SessionTitle(SessionSummary? summary) =>
        summary is null ? SessionLabel : $"{summary.Goal ?? summary.Id} | {SessionLabel}";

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

    public static string BadgeClass(CommitMessage commit) => !commit.IsCommitted && commit.IsReady(CommitFacts.Of(commit.Detail)) ? Success : Neutral;

    public static string BadgeClass(SessionHandoff handoff) => handoff.TakenAt is null ? Warning : Success;

    public static string BadgeClass(TimelineKind kind) => kind switch
    {
        TimelineKind.Operator => Info,
        TimelineKind.Agent => Success,
        TimelineKind.Failure => Danger,
        _ => Neutral,
    };

    public static string BadgeClass(SessionCommand command) => command switch
    {
        { Outcome: CommandOutcome.Done } => Success,
        { Outcome: CommandOutcome.Refused or CommandOutcome.Expired } => Warning,
        { Outcome: CommandOutcome.Failed } => Danger,
        { Outcome: CommandOutcome.Canceled } => Neutral,
        { TakenAt: not null } => Info,
        _ => Neutral,
    };

    public static string BadgeClass(RunResult result) => result switch
    {
        { Current: true } => Success,
        { Verdict: RunVerdict.Running } => Info,
        { Verdict: RunVerdict.Failed } => Danger,
        { Verdict: RunVerdict.Superseded or RunVerdict.Landed } => Neutral,
        _ => Warning,
    };

    public static string BadgeClass(StepVerdict verdict) => verdict switch
    {
        StepVerdict.Passed or StepVerdict.Carried => Success,
        StepVerdict.Failed => Danger,
        _ => Neutral,
    };

    public static string BadgeClass(InvestigationStatus status) => status switch
    {
        InvestigationStatus.Open => Danger,
        InvestigationStatus.Diagnosed or InvestigationStatus.FixDrafted => Warning,
        InvestigationStatus.FixLanded or InvestigationStatus.FixDeployed => Info,
        InvestigationStatus.Validated => Success,
        _ => Neutral,
    };

    public static string BadgeClass(DraftStatus status) => status switch
    {
        DraftStatus.Ready => Success,
        DraftStatus.Red => Danger,
        DraftStatus.Clean => Neutral,
        _ => Warning,
    };

    public static string BadgeClass(SessionPresence presence) => presence == SessionPresence.Active ? Success : Neutral;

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
        { MarkedAt: not null } => MarkedCommittedLabel,
        _ => commit.IsReady(CommitFacts.Of(commit.Detail)) ? CommitReadyLabel : CommitNotReadyLabel,
    };

    public static string Label(SessionHandoff handoff) => handoff.TakenAt is null ? WaitingLabel : TakenLabel;

    public static string Label(TimelineKind kind) => kind switch
    {
        TimelineKind.Operator => OperatorRoleLabel,
        TimelineKind.Agent => AgentRoleLabel,
        TimelineKind.Failure => FailedLabel,
        _ => ToolLabel,
    };

    public static string Label(SessionCommand command) => command switch
    {
        { Outcome: CommandOutcome.Done } => DoneLabel,
        { Outcome: CommandOutcome.Refused } => RefusedLabel,
        { Outcome: CommandOutcome.Failed } => FailedLabel,
        { Outcome: CommandOutcome.Expired } => ExpiredLabel,
        { Outcome: CommandOutcome.Canceled } => CanceledLabel,
        { TakenAt: not null } => RunningLabel,
        _ => WaitingLabel,
    };

    public static string Label(RunResult result) => result switch
    {
        { Current: true } => CurrentLabel,
        { Verdict: RunVerdict.Running } => RunningLabel,
        { Verdict: RunVerdict.Failed } => FailedLabel,
        { Verdict: RunVerdict.Stopped } => StoppedLabel,
        { Verdict: RunVerdict.Drifted } => DriftedLabel,
        { Verdict: RunVerdict.Superseded } => SupersededLabel,
        { Verdict: RunVerdict.Landed } => LandedLabel,
        _ => OutdatedLabel,
    };

    public static string Label(InvestigationStatus status) => status switch
    {
        InvestigationStatus.Open => OpenLabel,
        InvestigationStatus.Diagnosed => DiagnosedLabel,
        InvestigationStatus.FixDrafted => FixDraftedLabel,
        InvestigationStatus.FixLanded => FixLandedLabel,
        InvestigationStatus.FixDeployed => FixDeployedLabel,
        InvestigationStatus.Validated => ValidatedLabel,
        _ => ClosedLabel,
    };

    public static string Label(DraftStatus status) => status switch
    {
        DraftStatus.Ready => CommitReadyLabel,
        DraftStatus.Red => FailedLabel,
        DraftStatus.Ungated => UntestedLabel,
        DraftStatus.Changed => ChangedLabel,
        DraftStatus.Outdated => OutdatedLabel,
        DraftStatus.Released => ReleasedLabel,
        DraftStatus.Stray => UndraftedLabel,
        _ => NoEditsLabel,
    };

    public static string Label(InvestigationRun run) => run switch
    {
        { CompletedAt: not null } => CompletedLabel,
        { StartedAt: not null } => RunningLabel,
        _ => WaitingLabel,
    };

    public static string Label(AskSource source) => source == AskSource.Chat ? AskedInChatLabel : AskedHereLabel;

    public static string Label(SessionPresence presence) => presence switch
    {
        SessionPresence.Active => ActiveLabel,
        SessionPresence.Quiet => QuietLabel,
        _ => EndedLabel,
    };

    public static SessionPresence Presence(DateTimeOffset lastSeenAt, DateTimeOffset? overAt, DateTimeOffset now)
    {
        if (overAt is not null)
        {
            return SessionPresence.Ended;
        }

        return now - lastSeenAt <= ActiveWindow ? SessionPresence.Active : SessionPresence.Quiet;
    }

    public static string OpenItems(long count) => Format(CultureInfo.InvariantCulture, OpenItemsFormat, count);

    public static string? Coverage(CommitFacts facts) => facts switch
    {
        { GateCoveredCount: CommitFacts.NoFiles } => NoGateCoverage,
        { GateState: null } => null,
        { IsGateCurrent: true } => Format(CultureInfo.InvariantCulture, CurrentCoverageFormat, facts.GateState, Reach(facts)),
        _ => Format(CultureInfo.InvariantCulture, OutdatedCoverageFormat, facts.GateState, Reach(facts)),
    };

    public static string Readiness(CommitMessage commit, CommitFacts facts)
    {
        if (commit.IsReady(facts))
        {
            return ReadyToCommit;
        }

        return $"{NotReadyToCommit} {(commit.Ready ? GateRunningReason : facts.NotReadyReason ?? NoReasonGiven)}";
    }

    public static string Timestamp(DateTimeOffset? at) =>
        at is { } value ? value.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture) : NeverTimestamp;

    public static string Timestamp(DateTimeOffset? at, ReaderClock? clock) =>
        at is { } value && clock is not null ? clock.Show(value) : Timestamp(at);

    public static string ElementId(string prefix, Guid id) => $"{prefix}-{id:N}";

    public static string ElementId(string prefix, string id) => $"{prefix}-{id}";

    public static string ElementId(string prefix, int index) => $"{prefix}-{index.ToString(CultureInfo.InvariantCulture)}";

    private static string Reach(CommitFacts facts) => facts is { GateCoveredCount: { } covered, FileCount: { } total }
        ? Format(CultureInfo.InvariantCulture, CoveredFilesFormat, covered, total)
        : UncountedFiles;
}
