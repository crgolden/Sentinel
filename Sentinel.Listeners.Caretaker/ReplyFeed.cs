namespace Sentinel.Listeners.Caretaker;

using System.Globalization;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ReplyFeed(DateTimeOffset GeneratedAt, IReadOnlyList<ReplyItem> Items)
{
    private const string ReportKind = "report";

    internal static ReplyFeed Of(IReadOnlyList<CaretakerEvent> events, DateTimeOffset now) => new(now, [.. events.Select(Item).OfType<ReplyItem>()]);

    private static ReplyItem? Item(CaretakerEvent item) =>
        item.FinishedAt is { } finishedAt && !string.IsNullOrWhiteSpace(item.Reply)
            ? new ReplyItem(item.Id.ToString(CultureInfo.InvariantCulture), $"{item.Source}: {item.SourceId}", ReportKind, finishedAt, item.Reply)
            : null;
}
