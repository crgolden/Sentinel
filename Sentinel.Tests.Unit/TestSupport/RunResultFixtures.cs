namespace Sentinel.Tests.Unit.TestSupport;

using Sentinel.RunResults;

internal static class RunResultFixtures
{
    internal static RunResult Result(RunVerdict verdict, bool current) => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewUtcTimestamp(),
        Generated.NewUtcTimestamp(),
        verdict,
        current,
        [Generated.NewLettersOnlyToken()],
        [new RunStep(Generated.NewDisplayName(), StepVerdict.Passed, Generated.NewMessageText(), Generated.NewCount())]);

    internal static ReportedRun Run() => new(Generated.NewLettersOnlyToken(), Result(RunVerdict.Passed, false));
}
