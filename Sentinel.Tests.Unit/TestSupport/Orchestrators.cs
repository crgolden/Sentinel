namespace Sentinel.Tests.Unit.TestSupport;

using Sentinel.Orchestrator;

internal static class Orchestrators
{
    internal static OrchestratorOptions Options() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewCount(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewMessageText());
}
