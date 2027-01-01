namespace Sentinel.Tests.Unit.Components;

using Bunit;
using Microsoft.AspNetCore.Components;
using Sentinel.Components.Shared;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class ConnectedContentTests : IDisposable
{
    private readonly ComponentHarness _harness = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_SaysItIsConnectingExactlyUntilThePageIsConnected(bool connected)
    {
        // Arrange
        var content = Generated.NewMessageText();
        _harness.Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), connected));

        // Act
        var cut = _harness.Context.Render<ConnectedContent>(parameters => parameters.AddChildContent(content));

        // Assert
        Assert.Equal(!connected, cut.FindAll($"#{ElementIds.ConnectionNotice}").Count > 0);
        Assert.Contains(content, cut.Find($"#{ElementIds.ConnectedContent}").TextContent, StringComparison.Ordinal);
    }

    public void Dispose() => _harness.Dispose();
}
