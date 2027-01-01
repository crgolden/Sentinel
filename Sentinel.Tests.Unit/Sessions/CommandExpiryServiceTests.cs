namespace Sentinel.Tests.Unit.Sessions;

using Microsoft.Extensions.Options;
using Moq;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class CommandExpiryServiceTests : IDisposable
{
    private readonly Mock<ICommandExpiry> _commands = new(MockBehavior.Strict);
    private readonly TimerSignalingTimeProvider _timeProvider = new();
    private readonly CommandExpiryOptions _options = new(Generated.NewCount(), Generated.NewCount());
    private readonly CommandExpiryService _service;

    public CommandExpiryServiceTests() => _service = new CommandExpiryService(_commands.Object, _timeProvider, Options.Create(_options));

    [Fact]
    public async Task Start_DatabaseFailsOnce_StillExpiresAtTheNextTick()
    {
        // Arrange
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _commands.SetupSequence(commands => commands.ExpireCommandsAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                first.SetResult();
                return Task.FromException(new InvalidOperationException(Generated.NewMessageText()));
            })
            .Returns(() =>
            {
                second.SetResult();
                return Task.CompletedTask;
            });
        await _service.StartAsync(TestContext.Current.CancellationToken);
        await _timeProvider.FirstTimerCreated;
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.IntervalSeconds));
        await first.Task.WaitAsync(TestContext.Current.CancellationToken);
        _commands.Invocations.Clear();

        // Act
        _timeProvider.Advance(TimeSpan.FromSeconds(_options.IntervalSeconds));
        await second.Task.WaitAsync(TestContext.Current.CancellationToken);
        await _service.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        _commands.Verify(commands => commands.ExpireCommandsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    public void Dispose() => _service.Dispose();
}
