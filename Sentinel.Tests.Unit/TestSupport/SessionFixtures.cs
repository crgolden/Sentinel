namespace Sentinel.Tests.Unit.TestSupport;

using System.Text.Json;
using Sentinel.Sessions;

internal static class SessionFixtures
{
    internal static SessionSummary Summary() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        Generated.NewUtcTimestamp(),
        Generated.NewUtcTimestamp(),
        null,
        null,
        Generated.NewCount(),
        Generated.NewCount(),
        Generated.NewCount(),
        Machine());

    internal static MachineStatus Machine() => new(Generated.NewLettersOnlyToken(), Generated.NewUtcTimestamp(), null);

    internal static SessionDetail Detail(params SessionQuestion[] questions) => new(Summary(), questions, [Item()], [Ask()], [LogEntry()], [Commit()]);

    internal static SessionQuestion Question() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        [Generated.NewDisplayName()],
        Generated.NewMessageText(),
        Generated.NewUtcTimestamp(),
        null,
        null,
        null,
        null);

    internal static CommitMessage Commit() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        true,
        JsonSerializer.SerializeToElement(Array.Empty<string>()),
        Generated.NewUtcTimestamp(),
        null);

    internal static SessionUpload Upload() => new(Generated.NewMessageText(), Generated.NewUtcTimestamp(), Generated.NewUtcTimestamp(), null);

    internal static SessionAsk Ask() => new(Generated.NewLettersOnlyToken(), Generated.NewUserId(), Generated.NewMessageText(), Generated.NewUtcTimestamp(), null, null);

    internal static SessionPermission Permission() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewDisplayName(),
        Generated.NewMessageText(),
        Generated.NewUtcTimestamp(),
        null,
        null,
        null);

    internal static SessionCommand Command() => new(
        Generated.NewUserId(),
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        CommandAction.Start,
        Generated.NewMessageText(),
        Generated.NewUtcTimestamp(),
        null,
        null,
        null,
        null);

    private static SessionItem Item() => new(
        Generated.NewLettersOnlyToken(),
        null,
        Generated.NewMessageText(),
        ItemState.Open,
        null,
        JsonSerializer.SerializeToElement(Array.Empty<string>()),
        Generated.NewUtcTimestamp());

    private static LogEntry LogEntry() => new(Generated.NewLettersOnlyToken(), Generated.NewUtcTimestamp(), Generated.NewMessageText(), Generated.NewMessageText());
}
