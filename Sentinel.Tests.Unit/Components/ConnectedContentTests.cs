namespace Sentinel.Tests.Unit.Components;

using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_SaysItIsConnectingExactlyUntilThePageIsConnected(bool connected)
    {
        // Arrange
        _harness.Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), connected));

        // Act
        var cut = _harness.Context.Render<ConnectedContent>(parameters => parameters.AddChildContent(Generated.NewMessageText()));

        // Assert
        Assert.Equal(!connected, cut.FindAll($"#{ElementIds.ConnectionNotice}").Count > 0);
    }

    [Fact]
    public void Render_NotConnected_LinksToThePageItself()
    {
        // Arrange
        var navigation = _harness.Context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(Generated.NewLettersOnlyToken());
        _harness.Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), false));

        // Act
        var cut = _harness.Context.Render<ConnectedContent>(parameters => parameters.AddChildContent(Generated.NewMessageText()));

        // Assert
        Assert.Equal(navigation.Uri, cut.Find($"#{ElementIds.ConnectionReload}").GetAttribute(AttributeNames.Href));
    }

    public void Dispose() => _harness.Dispose();
}
