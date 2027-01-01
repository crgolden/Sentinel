namespace Sentinel.Sessions;

using System.Text.Json;

public sealed record CommitFacts
{
    internal const string CheckoutName = "checkout";

    internal const string FileCountName = "fileCount";

    internal const string GateCoveredCountName = "gateCoveredCount";

    internal const string GateVerdictName = "gateVerdict";

    internal const string GateStateName = "gateState";

    internal const string GateCompletedAtName = "gateCompletedAt";

    internal const string GateUnprovenName = "gateUnproven";

    internal const string NotReadyReasonName = "notReadyReason";

    internal const int NoFiles = 0;

    internal const string CurrentGateState = "GREEN-CURRENT";

    internal const string RunningGateState = "RUNNING";

    public string? Checkout { get; init; }

    public int? FileCount { get; init; }

    public int? GateCoveredCount { get; init; }

    public string? GateVerdict { get; init; }

    public string? GateState { get; init; }

    public DateTimeOffset? GateCompletedAt { get; init; }

    public IReadOnlyList<string> GateUnproven { get; init; } = [];

    public string? NotReadyReason { get; init; }

    public bool IsGateCurrent => string.Equals(GateState, CurrentGateState, StringComparison.Ordinal);

    public bool IsGateRunning => string.Equals(GateState, RunningGateState, StringComparison.Ordinal);

    public static CommitFacts Of(JsonElement detail) => detail.ValueKind == JsonValueKind.Object
        ? new CommitFacts
        {
            Checkout = Text(detail, CheckoutName),
            FileCount = Count(detail, FileCountName),
            GateCoveredCount = Count(detail, GateCoveredCountName),
            GateVerdict = Text(detail, GateVerdictName),
            GateState = Text(detail, GateStateName),
            GateCompletedAt = Instant(detail, GateCompletedAtName),
            GateUnproven = Texts(detail, GateUnprovenName),
            NotReadyReason = Text(detail, NotReadyReasonName),
        }
        : new CommitFacts();

    private static string? Text(JsonElement detail, string name) =>
        detail.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Count(JsonElement detail, string name) =>
        detail.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) ? count : null;

    private static DateTimeOffset? Instant(JsonElement detail, string name) =>
        detail.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.TryGetDateTimeOffset(out var at) ? at : null;

    private static IReadOnlyList<string> Texts(JsonElement detail, string name) =>
        detail.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? [.. value.EnumerateArray().Select(entry => entry.ToString())] : [];
}
