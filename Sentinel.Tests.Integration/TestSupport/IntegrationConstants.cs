namespace Sentinel.Tests.Integration.TestSupport;

internal static class IntegrationConstants
{
    internal const string Stylesheet = "/app.css";

    internal const string ConnectionScript = "/connection.js";

    internal const string AntiforgeryField = "__RequestVerificationToken";

    internal const string FormFieldPattern = "name=\"{0}\" value=\"(?<{0}>[^\"]*)\"";

    internal const string BrowserLineEnding = "\r\n";

    internal const string StoredLineEnding = "\n";

    internal const string ThemeToken = "--color-accent";

    internal const string CollectionName = "Integration";

    internal const int TestDatabase = 1;

    internal const int SigningKeyBits = 2048;

    internal const string Unstorable = "\0";

    internal const string TestDatabaseSuffix = "_test";

    internal const string RecordExtension = ".json";

    internal const string ReportsFolder = "reports";

    internal const string ReportExtension = ".html";

    internal const string CheckoutName = "checkout";

    internal const string ClearRunQueues = "TRUNCATE run_queue_entries, active_runs";

    internal const string ClearCommands = "TRUNCATE session_commands";

    internal const string AgeCommands = "UPDATE session_commands SET requested_at = requested_at - interval '1 day'";

    internal const string AnswerWithoutSentinel =
        "WITH next AS (UPDATE operator_changes SET revision = revision + 1 RETURNING revision) " +
        "UPDATE session_questions SET answer = $2, answered_at = now(), answered_by = $3, revision = next.revision " +
        "FROM next WHERE session_id = $1";

    internal const string ClearCaretaker = "TRUNCATE caretaker_events, caretaker_timers";

    internal const string CaretakerPoll = "00:00:00.0200000";

    internal const int CaretakerLanes = 1;

    internal const int CaretakerOperatorLanes = 1;

    internal const int CaretakerAttempts = 2;

    internal const string FirstRule = "0";

    internal const string TurnFile = "sync/turn.json";

    internal const string ThisMachine = ".";

    internal const int AnswerSeconds = 100;

    internal const long BeforeAnyChange = 0;

    internal const string OperatorHeader = "X-Integration-Operator";

    internal const string RoleHeader = "X-Integration-Role";

    internal const string ApprovalPrefix = "approve:";

    internal const string EchoPrefix = "echo: ";

    internal const string SlowPrefix = "slow:";

    internal const string ApprovedReply = "approved";

    internal const string RejectedReply = "rejected";

    internal static readonly TimeSpan RunLimit = TimeSpan.FromHours(1);
}
