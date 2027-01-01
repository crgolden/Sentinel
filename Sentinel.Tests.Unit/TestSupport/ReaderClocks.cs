namespace Sentinel.Tests.Unit.TestSupport;

using System.Globalization;
using Sentinel.Components.Shared;

internal static class ReaderClocks
{
    private static readonly TimeZoneInfo[] ZonesAwayFromUtc = [.. TimeZoneInfo.GetSystemTimeZones().Where(zone => zone.BaseUtcOffset != TimeSpan.Zero)];

    private static readonly CultureInfo[] Cultures = CultureInfo.GetCultures(CultureTypes.SpecificCultures);

    internal static ReaderClock Clock() => new(ZonesAwayFromUtc[Random.Shared.Next(ZonesAwayFromUtc.Length)], Cultures[Random.Shared.Next(Cultures.Length)]);

    internal static ReaderSettings Settings(ReaderClock clock) => new(clock.Culture.Name, clock.Zone.Id);
}
