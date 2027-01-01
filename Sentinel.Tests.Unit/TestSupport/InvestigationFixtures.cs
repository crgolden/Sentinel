namespace Sentinel.Tests.Unit.TestSupport;

using Sentinel.Investigations;

internal static class InvestigationFixtures
{
    internal static InvestigationDraft Draft() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        DraftStatus.Ready,
        Generated.NewMessageText(),
        [Generated.NewLettersOnlyToken()],
        Generated.NewMessageText());

    internal static InvestigationRun Run() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewUtcTimestamp(),
        null,
        null,
        null,
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText());

    internal static ReportedInvestigation Reported() => new(
        Generated.NewLettersOnlyToken(),
        new Investigation(
            Generated.NewLettersOnlyToken(),
            Generated.NewMessageText(),
            InvestigationStatus.Open,
            Generated.NewLettersOnlyToken(),
            Generated.NewMessageText(),
            Generated.NewMessageText(),
            Generated.NewUtcTimestamp(),
            Generated.NewUtcTimestamp(),
            [Run()],
            Draft()));
}
