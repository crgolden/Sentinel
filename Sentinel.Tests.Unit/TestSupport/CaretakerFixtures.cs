namespace Sentinel.Tests.Unit.TestSupport;

using Sentinel.Listeners.Caretaker;

internal static class CaretakerFixtures
{
    private const int Lanes = 1;

    private const int OperatorLanes = 1;

    internal static CaretakerOptions Options() => new(
        Lanes,
        OperatorLanes,
        Generated.NewHeartbeatInterval(),
        Generated.NewHeartbeatInterval(),
        Generated.NewCount(),
        Generated.NewHeartbeatInterval(),
        Generated.NewHeartbeatInterval(),
        Generated.NewHeartbeatInterval(),
        Generated.NewCount());

    internal static TextOptions Text() => new(
        $"{Generated.NewLettersOnlyToken()} {{0}}",
        $"{Generated.NewLettersOnlyToken()} {{0}}",
        Generated.NewMessageText(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        $"{{0}} {Generated.NewLettersOnlyToken()} {{1}}");

    internal static CaretakerEvent Event(EventState state) => new(
        Generated.NewCount(),
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        Generated.NewUserId(),
        state,
        Generated.NewCount(),
        null,
        null,
        null,
        null,
        Generated.NewUtcTimestamp());
}
