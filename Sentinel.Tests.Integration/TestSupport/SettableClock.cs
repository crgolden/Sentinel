namespace Sentinel.Tests.Integration.TestSupport;

internal sealed class SettableClock : TimeProvider
{
    internal DateTimeOffset Now { get; set; } = Generated.NewUtcTimestampAtSecondPrecision();

    public override DateTimeOffset GetUtcNow() => Now;
}
