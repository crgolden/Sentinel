namespace Sentinel.Tests.Unit.Components;

using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Sentinel.Components.Shared;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class ReaderClockTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly ReaderClock _clock = ReaderClocks.Clock();
    private readonly DateTimeOffset _at = Generated.NewUtcTimestamp();

    [Fact]
    public void Show_WritesTheTimeInTheReadersZoneAndCulture()
    {
        // Act
        var shown = _clock.Show(_at);

        // Assert
        Assert.Equal(TimeZoneInfo.ConvertTime(_at, _clock.Zone).ToString(ReaderClock.Format, _clock.Culture), shown);
    }

    [Fact]
    public void Of_KnownSettings_IsTheReadersClock()
    {
        // Act
        var clock = ReaderClock.Of(ReaderClocks.Settings(_clock));

        // Assert
        Assert.Equal((_clock.Zone.Id, _clock.Culture.Name), (clock?.Zone.Id, clock?.Culture.Name));
    }

    [Fact]
    public void Of_UnknownZone_IsNoClock()
    {
        // Act
        var clock = ReaderClock.Of(ReaderClocks.Settings(_clock) with { TimeZone = Generated.NewLettersOnlyToken() });

        // Assert
        Assert.Null(clock);
    }

    [Fact]
    public void Page_Connected_ShowsItsTimesInTheReadersZone()
    {
        // Arrange
        _harness.BrowserReads(ReaderClocks.Settings(_clock));

        // Act
        var cut = RenderMoment();

        // Assert
        cut.WaitForAssertion(() => Assert.Equal(_clock.Show(_at), cut.Find(HtmlConstants.Time).TextContent));
        Assert.Equal(_at.ToString(DisplayMapper.MachineTimestampFormat, CultureInfo.InvariantCulture), cut.Find(HtmlConstants.Time).GetAttribute(HtmlConstants.DateTime));
    }

    [Fact]
    public void Page_BrowserNamesNoZone_ShowsItsTimesInUtc()
    {
        // Arrange
        _harness.BrowserRefusesItsClock(new JSException(Generated.NewMessageText()));

        // Act
        var cut = RenderMoment();

        // Assert
        Assert.Equal(DisplayMapper.Timestamp(_at), cut.Find(HtmlConstants.Time).TextContent);
    }

    public void Dispose() => _harness.Dispose();

    private IRenderedComponent<ConnectedContent> RenderMoment()
    {
        _harness.Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), true));
        return _harness.Context.Render<ConnectedContent>(parameters => parameters.AddChildContent<Moment>(moment => moment.Add(shown => shown.At, _at)));
    }
}
