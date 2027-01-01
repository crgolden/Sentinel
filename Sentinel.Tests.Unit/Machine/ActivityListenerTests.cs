namespace Sentinel.Tests.Unit.Machine;

using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using Moq;
using Sentinel.Machine;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class ActivityListenerTests : IDisposable
{
    private readonly Mock<ISessionApi> _api = new(MockBehavior.Strict);
    private readonly TimerSignalingTimeProvider _timeProvider = new();
    private readonly SyncOptions _options = new(Generated.NewText(), Generated.NewCount(), Generated.NewCount(), Generated.NewCount());
    private readonly ActivityListener _listener;

    public ActivityListenerTests() => _listener = new ActivityListener(_api.Object, _timeProvider, Options.Create(_options));

    [Fact]
    public async Task Listen_Changed_LeavesAnArrivalToTakeOnce()
    {
        // Arrange
        Stream(ActivityListener.Changed);

        // Act
        await _listener.ListenAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(_listener.TakeArrival());
        Assert.False(_listener.TakeArrival());
    }

    [Fact]
    public async Task Listen_AnyOtherEvent_LeavesNoArrival()
    {
        // Arrange
        Stream(Generated.NewLettersOnlyToken());

        // Act
        await _listener.ListenAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.False(_listener.TakeArrival());
    }

    [Fact]
    public async Task Listen_ConnectionRefused_KeepsTheReasonAndIsNotListening()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        _api.Setup(api => api.ActivityAsync(It.IsAny<CancellationToken>())).Throws(failure);

        // Act
        await _listener.ListenAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((false, failure.Message), (_listener.Listening, _listener.Failure));
    }

    [Fact]
    public async Task Listen_StreamGoesSilent_StopsListening()
    {
        // Arrange
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _api.Setup(api => api.ActivityAsync(It.IsAny<CancellationToken>())).Returns((CancellationToken token) => SilentAfterOneAsync(opened, token));
        var listening = _listener.ListenAsync(TestContext.Current.CancellationToken);
        await opened.Task;
        var before = _listener.Listening;

        // Act
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.SilenceSeconds));
        await listening;

        // Assert
        Assert.Equal((true, false), (before, _listener.Listening));
    }

    [Fact]
    public async Task Wait_IntervalPasses_Returns()
    {
        // Arrange
        var waiting = _listener.WaitAsync(TestContext.Current.CancellationToken);

        // Act
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.IntervalSeconds));
        await waiting;

        // Assert
        Assert.True(waiting.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Wait_WokenBefore_ReturnsAtOnceAndOnlyOnce()
    {
        // Arrange
        _listener.Wake();

        // Act
        var first = _listener.WaitAsync(TestContext.Current.CancellationToken);
        await first;
        var second = _listener.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.False(second.IsCompleted);
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.IntervalSeconds));
        await second;
    }

    [Fact]
    public async Task Wait_SomethingChanged_ReturnsAndLeavesTheArrival()
    {
        // Arrange
        Stream(ActivityListener.Changed);
        await _listener.ListenAsync(TestContext.Current.CancellationToken);

        // Act
        await _listener.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(_listener.TakeArrival());
    }

    public void Dispose() => _listener.Dispose();

    private static async IAsyncEnumerable<string> SilentAfterOneAsync(TaskCompletionSource opened, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return ActivityListener.Changed;
        opened.SetResult();
        await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
    }

    private void Stream(params string[] types) =>
        _api.Setup(api => api.ActivityAsync(It.IsAny<CancellationToken>())).Returns(types.ToAsyncEnumerable());
}
