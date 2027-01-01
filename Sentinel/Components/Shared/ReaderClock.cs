namespace Sentinel.Components.Shared;

using System.Globalization;

public sealed record ReaderClock(TimeZoneInfo Zone, CultureInfo Culture)
{
    public const string Format = "G";

    public static ReaderClock? Of(ReaderSettings settings) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZone, out var zone) ? new ReaderClock(zone, CultureOf(settings.Locale)) : null;

    public string Show(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Zone).ToString(Format, Culture);

    private static CultureInfo CultureOf(string locale)
    {
        try
        {
            return CultureInfo.GetCultureInfo(locale);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
