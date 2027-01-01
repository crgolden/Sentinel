namespace Sentinel.Tests.Unit.Sessions;

using Microsoft.Extensions.Caching.Memory;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class CarriedSessionsTests : IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly CarriedSessions _carried;

    public CarriedSessionsTests()
    {
        _carried = new CarriedSessions(_cache);
    }

    [Fact]
    public void Take_KeptSession_GivesItOnce()
    {
        // Arrange
        var session = SessionFixtures.Detail();
        var token = _carried.Keep(session);

        // Act
        var first = _carried.Take(token);
        var second = _carried.Take(token);

        // Assert
        Assert.Same(session, first);
        Assert.Null(second);
    }

    [Fact]
    public void Take_NothingCarried_GivesNothing()
    {
        // Act
        var taken = _carried.Take(null);

        // Assert
        Assert.Null(taken);
    }

    public void Dispose() => _cache.Dispose();
}
