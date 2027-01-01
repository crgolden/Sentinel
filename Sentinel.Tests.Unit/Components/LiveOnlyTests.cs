namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;
using Sentinel.Components.Shared;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class LiveOnlyTests : IDisposable
{
    private readonly ComponentHarness _harness = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_DisablesItsControlsExactlyUntilThePageIsConnected(bool connected)
    {
        // Arrange
        var content = Generated.NewMessageText();
        _harness.Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), connected));

        // Act
        var cut = _harness.Context.Render<LiveOnly>(parameters => parameters.AddChildContent(content));

        // Assert
        var controls = Assert.Single(cut.Nodes.OfType<IElement>());
        Assert.Equal(!connected, controls.HasAttribute(AttributeNames.Disabled));
        Assert.Contains(content, controls.TextContent, StringComparison.Ordinal);
    }

    public void Dispose() => _harness.Dispose();
}
