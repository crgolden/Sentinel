namespace Sentinel.Tests.Unit.Sessions;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Sentinel.Sessions;

[Trait("Category", "Unit")]
public sealed class SessionActivityTests
{
    private readonly FakeTimeProvider _timeProvider = new();
    private readonly SessionActivityOptions _options = new(Generated.NewCount());
    private readonly SessionActivity _activity;

    public SessionActivityTests() => _activity = new SessionActivity(_timeProvider, Options.Create(_options));

    [Fact]
    public async Task Listen_JustConnected_SaysChangedAtOnce()
    {
        // Arrange
        await using var events = _activity.ListenAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // Act
        await events.MoveNextAsync();

        // Assert
        Assert.Equal(SessionActivity.Changed, events.Current.EventType);
    }

    [Fact]
    public async Task Listen_Signaled_TellsEveryListener()
    {
        // Arrange
        await using var first = _activity.ListenAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await using var second = _activity.ListenAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await first.MoveNextAsync();
        await second.MoveNextAsync();

        // Act
        _activity.Signal();
        await first.MoveNextAsync();
        await second.MoveNextAsync();

        // Assert
        Assert.Equal((SessionActivity.Changed, SessionActivity.Changed), (first.Current.EventType, second.Current.EventType));
    }

    [Fact]
    public async Task Listen_NothingHappens_SaysIdleAtTheHeartbeat()
    {
        // Arrange
        await using var events = _activity.ListenAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await events.MoveNextAsync();
        var next = events.MoveNextAsync();

        // Act
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.HeartbeatSeconds));
        await next;

        // Assert
        Assert.Equal(SessionActivity.Idle, events.Current.EventType);
    }

    [Fact]
    public async Task Listen_Stopped_Ends()
    {
        // Arrange
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var events = _activity.ListenAsync(stop.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await events.MoveNextAsync();
        var next = events.MoveNextAsync();

        // Act
        await stop.CancelAsync();
        var more = await next;

        // Assert
        Assert.False(more);
    }
}
