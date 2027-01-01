namespace Sentinel.Tests.Unit.Machine;

using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Moq;
using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class OutputReporterTests
{
    private readonly Mock<IOutputSource> _source = new(MockBehavior.Strict);
    private readonly Mock<IOutputApi> _api = new(MockBehavior.Strict);
    private readonly OutputReporter _reporter;
    private readonly string _output = Generated.NewText();
    private readonly List<string> _sent = [];

    public OutputReporterTests()
    {
        _source.Setup(source => source.ReadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_output);
        _reporter = new OutputReporter(_source.Object, _api.Object, TimeProvider.System, new RunResultOptions(Generated.NewCount()));
    }

    [Fact]
    public async Task Report_SameOutputAgain_SendsItOnce()
    {
        // Arrange
        Answer(null);
        await _reporter.ReportAsync(TestContext.Current.CancellationToken);

        // Act
        await _reporter.ReportAsync(TestContext.Current.CancellationToken);

        // Assert
        _api.Verify(api => api.SendAsync(_output, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Report_Refused_KeepsTheReason()
    {
        // Arrange
        var reason = Generated.NewMessageText();
        Answer(reason);

        // Act
        await _reporter.ReportAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(reason, _reporter.Failure);
    }

    [Fact]
    public async Task Report_AfterARefusal_SendsTheSameOutputAgain()
    {
        // Arrange
        Answer(Generated.NewMessageText());
        await _reporter.ReportAsync(TestContext.Current.CancellationToken);

        // Act
        await _reporter.ReportAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([_output, _output], _sent);
    }

    [Fact]
    public async Task Report_SentinelUnreachable_KeepsTheReason()
    {
        // Arrange
        var failure = new HttpRequestException(Generated.NewMessageText());
        _api.Setup(api => api.SendAsync(_output, It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        // Act
        await _reporter.ReportAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(failure.Message, _reporter.Failure);
    }

    [Fact]
    public async Task Run_NoCommand_AsksNothing()
    {
        // Act
        await _reporter.RunAsync(TestContext.Current.CancellationToken);

        // Assert
        _source.VerifyNoOtherCalls();
    }

    [Fact]
    public void Options_CommandLeftOut_BindsToNoParts()
    {
        // Arrange
        using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new { IntervalSeconds = Generated.NewCount() }));
        var configuration = new ConfigurationBuilder().AddJsonStream(stream).Build();

        // Act
        var options = configuration.Get<SessionStateOptions>();

        // Assert
        Assert.Empty(Assert.IsType<SessionStateOptions>(options).Command);
    }

    private void Answer(string? refusal) =>
        _api.Setup(api => api.SendAsync(Capture.In(_sent), It.IsAny<CancellationToken>())).ReturnsAsync(refusal);
}
