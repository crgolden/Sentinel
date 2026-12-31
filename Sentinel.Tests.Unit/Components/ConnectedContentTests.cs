namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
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
    public void Render_DisablesItsControlsExactlyUntilThePageIsConnected(bool connected)
    {
        // Arrange
        var content = Generated.NewMessageText();
        _harness.Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), connected));

        // Act
        var cut = _harness.Context.Render<ConnectedContent>(parameters => parameters.AddChildContent(content));

        // Assert
        var fieldset = cut.Find($"#{ElementIds.ConnectedContent}");
        Assert.Equal(!connected, fieldset.HasAttribute(AttributeNames.Disabled));
        Assert.Contains(content, fieldset.TextContent, StringComparison.Ordinal);
    }

    public void Dispose() => _harness.Dispose();
}
