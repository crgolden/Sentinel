namespace Sentinel.Tests.Unit.TestSupport;

using Sentinel.Sessions;

internal static class BoardFixtures
{
    internal static HeldClaim Claim() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewUtcTimestamp(),
        new FileClaim(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), [Generated.NewLettersOnlyToken()], Generated.NewUtcTimestamp(), null));

    internal static SessionHandoff Handoff() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewUtcTimestamp(),
        null,
        null);

    internal static ListedReport Report() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        new SessionReport(Generated.NewLettersOnlyToken(), Generated.NewLettersOnlyToken(), Generated.NewDisplayName(), Generated.NewMessageText(), Generated.NewUtcTimestamp())
        {
            Findings = [new ReportFinding(Generated.NewLettersOnlyToken(), Generated.NewMessageText())],
        });
}
