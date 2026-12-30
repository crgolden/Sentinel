namespace Sentinel.Tests.Unit.Orchestrator;

using Microsoft.Extensions.AI;
using Moq;
using Sentinel.Conversations;
using Sentinel.Dispatch;
using Sentinel.Listeners;
using Sentinel.Orchestrator;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class ListenerToolsetTests
{
    private readonly Mock<IListenerDirectory> _directory = new(MockBehavior.Strict);
    private readonly Mock<IListenerRunner> _runner = new(MockBehavior.Strict);
    private readonly OrchestratorOptions _options = Orchestrators.Options();
    private readonly ConversationKey _origin = ConversationKey.Orchestrator(Generated.NewUserId());
    private readonly ListenerToolset _toolset;

    public ListenerToolsetTests() => _toolset = new ListenerToolset(_directory.Object, _runner.Object, _options, _origin);

    [Fact]
    public void Create_WithACaretaker_IncludesTheApprovalGatedRelay()
    {
        // Arrange
        _directory.Setup(directory => directory.Listeners).Returns([ListenerFixtures.Online(ListenerFixtures.Definition(ListenerKind.Caretaker))]);

        // Act
        var tools = _toolset.Create();

        // Assert
        Assert.Equal([ListenerToolset.ListListenersName, ListenerToolset.AskListenerName, ListenerToolset.RelayToCaretakerName], tools.Select(tool => tool.Name));
        Assert.IsType<ApprovalRequiredAIFunction>(Assert.Single(tools, tool => string.Equals(tool.Name, ListenerToolset.RelayToCaretakerName, StringComparison.Ordinal)));
    }

    [Fact]
    public void Create_WithoutACaretaker_LeavesOutTheRelay()
    {
        // Arrange
        _directory.Setup(directory => directory.Listeners).Returns([ListenerFixtures.Online(ListenerFixtures.Definition())]);

        // Act
        var tools = _toolset.Create();

        // Assert
        Assert.Equal([ListenerToolset.ListListenersName, ListenerToolset.AskListenerName], tools.Select(tool => tool.Name));
    }

    [Fact]
    public void Create_NeverExposesAnApprovalDecision()
    {
        // Arrange
        IReadOnlyList<string> nonDecisionToolNames = [ListenerToolset.ListListenersName, ListenerToolset.AskListenerName, ListenerToolset.RelayToCaretakerName];
        _directory.Setup(directory => directory.Listeners).Returns([ListenerFixtures.Online(ListenerFixtures.Definition(ListenerKind.Caretaker))]);

        // Act
        var tools = _toolset.Create();

        // Assert
        Assert.All(tools, tool => Assert.Contains(tool.Name, nonDecisionToolNames));
    }

    [Fact]
    public void Create_ArgumentConstants_MatchTheFunctionSchemaParameterNames()
    {
        // Arrange
        _directory.Setup(directory => directory.Listeners).Returns([ListenerFixtures.Online(ListenerFixtures.Definition(ListenerKind.Caretaker))]);

        // Act
        var tools = _toolset.Create();

        // Assert
        Assert.Equal([ListenerToolset.ListenerIdArgument, ListenerToolset.MessageArgument], ParameterNames(tools, ListenerToolset.AskListenerName));
        Assert.Equal([ListenerToolset.MessageArgument], ParameterNames(tools, ListenerToolset.RelayToCaretakerName));
    }

    [Fact]
    public void ListListeners_SummarizesEveryListener()
    {
        // Arrange
        var online = ListenerFixtures.Online(ListenerFixtures.Definition());
        _directory.Setup(directory => directory.Listeners).Returns([online]);

        // Act
        var summaries = _toolset.ListListeners();

        // Assert
        var summary = Assert.Single(summaries);
        Assert.Equal((online.Id, online.Definition.DisplayName, ListenerState.Online, online.Card?.Description), (summary.Id, summary.DisplayName, summary.State, summary.Description));
        Assert.Equal(online.Card?.Skills.Select(skill => skill.Name), summary.Skills);
    }

    [Fact]
    public async Task AskListenerAsync_UnknownListener_ReportsItWithoutRunningAnything()
    {
        // Arrange
        var listenerId = Generated.NewLettersOnlyToken();
        _directory.Setup(directory => directory.Find(listenerId)).Returns((ListenerSnapshot?)null);

        // Act
        var result = await _toolset.AskListenerAsync(listenerId, Generated.NewMessageText(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new ListenerToolResult(listenerId, RunState.Failed, _options.ListenerNotFound, null), result);
    }

    [Fact]
    public async Task AskListenerAsync_Caretaker_IsRefusedSoTheRelayStaysApprovalGated()
    {
        // Arrange
        var caretaker = ListenerFixtures.Online(ListenerFixtures.Definition(ListenerKind.Caretaker));
        _directory.Setup(directory => directory.Find(caretaker.Id)).Returns(caretaker);

        // Act
        var result = await _toolset.AskListenerAsync(caretaker.Id, Generated.NewMessageText(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RunState.Failed, result.Status);
    }

    [Fact]
    public async Task AskListenerAsync_ToolListener_RunsATurnLinkedToTheOrchestratorConversation()
    {
        // Arrange
        var listener = ListenerFixtures.Online(ListenerFixtures.Definition());
        var message = Generated.NewMessageText();
        var reply = Generated.NewMessageText();
        var expected = DispatchCommand.Message(new ConversationKey(_origin.OperatorId, listener.Id), message, _origin);
        _directory.Setup(directory => directory.Find(listener.Id)).Returns(listener);
        _runner.Setup(runner => runner.RunAsync(expected, It.IsAny<CancellationToken>())).ReturnsAsync(new ListenerTurnResult(RunState.Completed, reply, null));

        // Act
        var result = await _toolset.AskListenerAsync(listener.Id, message, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new ListenerToolResult(listener.Id, RunState.Completed, reply, null), result);
    }

    [Fact]
    public async Task RelayToCaretakerAsync_NoCaretaker_ReportsIt()
    {
        // Arrange
        _directory.Setup(directory => directory.Listeners).Returns([]);

        // Act
        var result = await _toolset.RelayToCaretakerAsync(Generated.NewMessageText(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(_options.CaretakerNotConfigured, result.Text);
    }

    [Fact]
    public async Task RelayToCaretakerAsync_Caretaker_RunsATurnOnTheCaretaker()
    {
        // Arrange
        var caretaker = ListenerFixtures.Online(ListenerFixtures.Definition(ListenerKind.Caretaker));
        var message = Generated.NewMessageText();
        var approval = ApprovalFixtures.Pending();
        _directory.Setup(directory => directory.Listeners).Returns([caretaker]);
        _runner.Setup(runner => runner.RunAsync(DispatchCommand.Message(new ConversationKey(_origin.OperatorId, caretaker.Id), message, _origin), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListenerTurnResult(RunState.AwaitingApproval, null, approval));

        // Act
        var result = await _toolset.RelayToCaretakerAsync(message, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new ListenerToolResult(caretaker.Id, RunState.AwaitingApproval, null, approval.Id), result);
    }

    private static IEnumerable<string> ParameterNames(IList<AITool> tools, string toolName) =>
        tools.OfType<AIFunction>()
            .Single(function => string.Equals(function.Name, toolName, StringComparison.Ordinal))
            .JsonSchema.GetProperty(JsonSchemaConstants.Properties)
            .EnumerateObject()
            .Select(property => property.Name);
}
