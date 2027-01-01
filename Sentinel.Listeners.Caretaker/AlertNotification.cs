namespace Sentinel.Listeners.Caretaker;

using System.Text.Json;

public sealed record AlertNotification(IReadOnlyList<JsonElement> Alerts)
{
    internal const string FiringStatus = "firing";

    private const string StatusProperty = "status";

    private const string FingerprintProperty = "fingerprint";

    private const string StartsAtProperty = "startsAt";

    internal IEnumerable<EventRequest> Firing() =>
        from alert in Alerts
        where string.Equals(Text(alert, StatusProperty), FiringStatus, StringComparison.Ordinal)
        select new EventRequest($"{Text(alert, FingerprintProperty)}@{Text(alert, StartsAtProperty)}", alert.GetRawText());

    private static string Text(JsonElement alert, string property) =>
        alert.ValueKind == JsonValueKind.Object
        && alert.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { } text
        && !string.IsNullOrWhiteSpace(text)
            ? text
            : throw new BadHttpRequestException($"An alert has no '{property}'.");
}
