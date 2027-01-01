namespace Sentinel.Components;

using Microsoft.AspNetCore.WebUtilities;
using Sentinel.Sessions;

public static class PageRoutes
{
    public const string OutcomeParameter = "outcome";

    public const string SentParameter = "sent";

    public const string Approvals = "approvals";

    public const string Logout = "logout";

    public const string Sessions = "sessions";

    public const string RunQueue = "run-queue";

    public const string RunResults = "run-results";

    public const string Investigations = "investigations";

    public const string Board = "board";

    public const string Reports = "reports";

    public const string ListenersPrefix = "listeners/";

    public static string Listener(string listenerId) => $"{ListenersPrefix}{listenerId}";

    public static string RepositoryRuns(string repository) => $"{RunResults}/{Uri.EscapeDataString(repository)}";

    public static string Investigation(string machineId, string id) => $"{Investigations}/{Uri.EscapeDataString(machineId)}/{Uri.EscapeDataString(id)}";

    public static string Session(string sessionId) => $"{Sessions}/{Uri.EscapeDataString(sessionId)}";

    public static string SessionAfter(string sessionId, OperatorOutcome? outcome, string? sentKey) =>
        QueryHelpers.AddQueryString(
            Session(sessionId),
            new Dictionary<string, string?>(StringComparer.Ordinal) { [OutcomeParameter] = outcome?.ToString(), [SentParameter] = sentKey });

    public static string Report(string sessionId, string reportId) => $"{Session(sessionId)}/{Reports}/{Uri.EscapeDataString(reportId)}";
}
