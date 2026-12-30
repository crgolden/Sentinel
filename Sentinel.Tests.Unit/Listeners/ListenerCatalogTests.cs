namespace Sentinel.Tests.Unit.Listeners;

using Sentinel.Listeners;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class ListenerCatalogTests
{
    [Fact]
    public void Validate_DistinctHttpsListeners_ReturnsThem()
    {
        // Arrange
        IReadOnlyList<ListenerDefinition> definitions = [ListenerFixtures.Definition(), ListenerFixtures.Definition(ListenerKind.Caretaker)];

        // Act
        var actual = ListenerCatalog.Validate(definitions);

        // Assert
        Assert.Same(definitions, actual);
    }

    [Fact]
    public void Validate_UppercaseId_Throws()
    {
        // Arrange
        var uppercaseId = Generated.NewHostLabel().ToUpperInvariant();
        var definition = ListenerFixtures.Definition() with { Id = uppercaseId };

        // Act
        var exception = Record.Exception(() => ListenerCatalog.Validate([definition]));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Validate_IdStartingWithADigit_Throws()
    {
        // Arrange
        var digitFirstId = $"{Generated.NewDigitsOnlyToken()}{Generated.NewLettersOnlyToken()}";
        var definition = ListenerFixtures.Definition() with { Id = digitFirstId };

        // Act
        var exception = Record.Exception(() => ListenerCatalog.Validate([definition]));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Validate_IdWithASpace_Throws()
    {
        // Arrange
        var spacedId = $"{Generated.NewLettersOnlyToken()} {Generated.NewLettersOnlyToken()}";
        var definition = ListenerFixtures.Definition() with { Id = spacedId };

        // Act
        var exception = Record.Exception(() => ListenerCatalog.Validate([definition]));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Validate_ReservedOrchestratorId_Throws()
    {
        // Arrange
        var definition = ListenerFixtures.Definition() with { Id = ListenerCatalog.OrchestratorTargetId };

        // Act
        var exception = Record.Exception(() => ListenerCatalog.Validate([definition]));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Validate_HttpBaseAddress_Throws()
    {
        // Arrange
        var definition = ListenerFixtures.Definition() with { BaseAddress = new UriBuilder(Uri.UriSchemeHttp, Generated.NewHostname()).Uri };

        // Act
        var exception = Record.Exception(() => ListenerCatalog.Validate([definition]));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Validate_DuplicateIds_Throws()
    {
        // Arrange
        var definition = ListenerFixtures.Definition();

        // Act
        var exception = Record.Exception(() => ListenerCatalog.Validate([definition, definition with { DisplayName = Generated.NewDisplayName() }]));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Validate_TwoCaretakers_Throws()
    {
        // Arrange
        IReadOnlyList<ListenerDefinition> definitions = [ListenerFixtures.Definition(ListenerKind.Caretaker), ListenerFixtures.Definition(ListenerKind.Caretaker)];

        // Act
        var exception = Record.Exception(() => ListenerCatalog.Validate(definitions));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }
}
