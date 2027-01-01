namespace Sentinel.Tests.Unit.Machine;

using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class RunQueuePipeTests : IDisposable
{
    private readonly RunQueueCarrier _carrier;
    private readonly RunQueuePipe _pipe;

    public RunQueuePipeTests()
    {
        var options = Options.Create(new RunQueueOptions(Generated.NewText(), Generated.NewCount()));
        var timeProvider = new FakeTimeProvider();
        _carrier = new RunQueueCarrier(Mock.Of<IRunQueueApi>(MockBehavior.Strict), Mock.Of<IRunQueueFiles>(MockBehavior.Strict), timeProvider, options);
        _pipe = new RunQueuePipe(_carrier, timeProvider, options);
    }

    [Fact]
    public async Task Answer_NothingSent_IsRefused()
    {
        // Act
        var answer = await _pipe.AnswerAsync(null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new RunQueueAnswer(null, RunQueuePipe.Unreadable), answer);
    }

    [Fact]
    public async Task Answer_NotJson_IsRefused()
    {
        // Act
        var answer = await _pipe.AnswerAsync(Generated.NewLettersOnlyToken(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new RunQueueAnswer(null, RunQueuePipe.Unreadable), answer);
    }

    [Theory]
    [InlineData(RunQueueActionKind.Join)]
    [InlineData(RunQueueActionKind.Expire)]
    [InlineData(RunQueueActionKind.Start)]
    public async Task Answer_OnlyTheSessionGiven_IsRefusedWithoutSending(RunQueueActionKind kind)
    {
        // Arrange
        var line = JsonSerializer.Serialize(new RunQueueRequest(kind, Generated.NewLettersOnlyToken(), null, null));

        // Act
        var answer = await _pipe.AnswerAsync(line, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new RunQueueAnswer(null, RunQueuePipe.Unreadable), answer);
    }

    [Theory]
    [InlineData(RunQueueActionKind.Join)]
    [InlineData(RunQueueActionKind.Leave)]
    [InlineData(RunQueueActionKind.Expire)]
    public async Task Answer_NoSessionGiven_IsRefusedWithoutSending(RunQueueActionKind kind)
    {
        // Arrange
        var line = JsonSerializer.Serialize(new RunQueueRequest(kind, null, Generated.NewDisplayName(), Generated.NewUtcTimestamp()));

        // Act
        var answer = await _pipe.AnswerAsync(line, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new RunQueueAnswer(null, RunQueuePipe.Unreadable), answer);
    }

    public void Dispose()
    {
        _pipe.Dispose();
        _carrier.Dispose();
    }
}
