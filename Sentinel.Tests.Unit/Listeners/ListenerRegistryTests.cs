namespace Sentinel.Tests.Unit.Listeners;

using Sentinel.Listeners;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class ListenerRegistryTests
{
    [Fact]
    public void Listeners_OrdersTheCaretakerFirstThenPinnedThenByName()
    {
        // Arrange
        var tool = ListenerFixtures.Definition() with { DisplayName = Generated.NewTokenFromSecondHalfOfAlphabet(Generated.NewCount()) };
        var pinned = ListenerFixtures.Definition(pinned: true);
        var caretaker = ListenerFixtures.Definition(ListenerKind.Caretaker);
        var other = ListenerFixtures.Definition() with { DisplayName = Generated.NewTokenFromFirstHalfOfAlphabet(Generated.NewCount()) };
        var registry = new ListenerRegistry([tool, pinned, caretaker, other]);

        // Act
        var ordered = registry.Listeners;

        // Assert
        Assert.Equal([caretaker.Id, pinned.Id, other.Id, tool.Id], ordered.Select(snapshot => snapshot.Id));
    }

    [Fact]
    public void Listeners_BeforeAnyRefresh_AreUnknown()
    {
        // Arrange
        var registry = new ListenerRegistry([ListenerFixtures.Definition()]);

        // Act
        var snapshot = Assert.Single(registry.Listeners);

        // Assert
        Assert.Equal(ListenerState.Unknown, snapshot.State);
    }

    [Fact]
    public void Update_StateChange_RaisesChangedAndReplacesTheSnapshot()
    {
        // Arrange
        var definition = ListenerFixtures.Definition();
        var registry = new ListenerRegistry([definition]);
        List<string> raised = [];
        registry.Changed += () => raised.Add(nameof(registry.Changed));
        var online = ListenerFixtures.Online(definition);

        // Act
        registry.Update(online);

        // Assert
        Assert.Single(raised);
        Assert.Same(online, registry.Find(definition.Id));
    }

    [Fact]
    public void Update_SameStateAndCardVersion_DoesNotRaiseChanged()
    {
        // Arrange
        var definition = ListenerFixtures.Definition();
        var registry = new ListenerRegistry([definition]);
        var online = ListenerFixtures.Online(definition);
        registry.Update(online);
        List<string> raised = [];
        registry.Changed += () => raised.Add(nameof(registry.Changed));

        // Act
        registry.Update(online with { LastCheckedAt = Generated.NewUtcTimestamp() });

        // Assert
        Assert.Empty(raised);
    }

    [Fact]
    public void Update_UnknownListener_Throws()
    {
        // Arrange
        var registry = new ListenerRegistry([ListenerFixtures.Definition()]);

        // Act
        var exception = Record.Exception(() => registry.Update(ListenerFixtures.Online(ListenerFixtures.Definition())));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Find_UnconfiguredId_ReturnsNull()
    {
        // Arrange
        var definition = ListenerFixtures.Definition();
        var registry = new ListenerRegistry([definition]);

        // Act
        var snapshot = registry.Find(Generated.NewTokenOtherThan(definition.Id));

        // Assert
        Assert.Null(snapshot);
    }

    [Fact]
    public void GetDefinitions_ReturnsEveryConfiguredDefinition()
    {
        // Arrange
        var definition = ListenerFixtures.Definition();
        var registry = new ListenerRegistry([definition]);

        // Act
        var definitions = registry.GetDefinitions();

        // Assert
        Assert.Equal([definition], definitions);
    }
}
