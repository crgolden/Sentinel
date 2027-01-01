namespace Sentinel.Tests.Unit.Caretaker;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Sentinel.Listeners.Caretaker;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class EventIntakeTests
{
    private readonly string _fingerprint = Generated.NewLettersOnlyToken();
    private readonly string _startsAt = Generated.NewLettersOnlyToken();

    [Fact]
    public void Firing_ResolvedAlert_IsLeftOut()
    {
        // Arrange
        var firing = Alert(AlertNotification.FiringStatus);
        var notification = new AlertNotification([firing, Alert(AlertConstants.ResolvedStatus)]);

        // Act
        var requests = notification.Firing().ToList();

        // Assert
        Assert.Equal(new EventRequest($"{_fingerprint}@{_startsAt}", firing.GetRawText()), Assert.Single(requests));
    }

    [Fact]
    public void Firing_AlertWithNoStatus_IsRefused()
    {
        // Arrange
        var notification = new AlertNotification([JsonSerializer.SerializeToElement(new { fingerprint = _fingerprint })]);

        // Act
        var thrown = Record.Exception(() => notification.Firing().ToList());

        // Assert
        Assert.IsType<BadHttpRequestException>(thrown);
    }

    [Fact]
    public void NameOf_ItsKey_IsTheSource()
    {
        // Arrange
        var (name, key) = (Generated.NewLettersOnlyToken(), Generated.NewSecretValue());
        var sources = new EventSources(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Generated.NewLettersOnlyToken()] = HashOf(Generated.NewSecretValue()),
            [name] = HashOf(key),
        });

        // Act
        var found = sources.NameOf(key);

        // Assert
        Assert.Equal(name, found);
    }

    [Fact]
    public void NameOf_AnotherKey_IsNoSource()
    {
        // Arrange
        var sources = new EventSources(new Dictionary<string, string>(StringComparer.Ordinal) { [Generated.NewLettersOnlyToken()] = HashOf(Generated.NewSecretValue()) });

        // Act
        var found = sources.NameOf(Generated.NewSecretValue());

        // Assert
        Assert.Null(found);
    }

    [Theory]
    [InlineData(EventSource.Operator)]
    [InlineData(EventSource.Timer)]
    [InlineData(EventSource.FollowUp)]
    public void Sources_NamedAsTheServicesOwn_AreRefused(string reserved)
    {
        // Arrange
        var keyHashes = new Dictionary<string, string>(StringComparer.Ordinal) { [reserved] = HashOf(Generated.NewSecretValue()) };

        // Act
        var thrown = Record.Exception(() => new EventSources(keyHashes));

        // Assert
        Assert.IsType<InvalidOperationException>(thrown);
    }

    private static string HashOf(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private JsonElement Alert(string status) => JsonSerializer.SerializeToElement(new { status, fingerprint = _fingerprint, startsAt = _startsAt });
}
