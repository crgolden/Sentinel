namespace Sentinel.Tests.Unit.Orchestrator;

using System.Text.Json;
using Microsoft.Extensions.AI;
using Sentinel.Orchestrator;

[Trait("Category", "Unit")]
public sealed class OrchestratorRunnerTests
{
    [Fact]
    public void ToolCallOf_FunctionCall_CapturesTheRequestCallNameAndArguments()
    {
        // Arrange
        var requestId = Generated.NewLettersOnlyToken();
        var argumentName = Generated.NewLettersOnlyToken();
        var argumentValue = Generated.NewMessageText();
        var call = new FunctionCallContent(Generated.NewLettersOnlyToken(), ListenerToolset.RelayToCaretakerName, new Dictionary<string, object?> { [argumentName] = argumentValue });

        // Act
        var toolCall = OrchestratorRunner.ToolCallOf(new ToolApprovalRequestContent(requestId, call));

        // Assert
        Assert.Equal((requestId, call.CallId, call.Name), (toolCall.RequestId, toolCall.CallId, toolCall.Name));
        Assert.Equal(argumentValue, JsonElement.Parse(toolCall.ArgumentsJson).GetProperty(argumentName).GetString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResponseOf_StoredToolCall_RebuildsTheResponseForTheSameCall(bool approved)
    {
        // Arrange
        var argumentName = Generated.NewLettersOnlyToken();
        var call = new FunctionCallContent(Generated.NewLettersOnlyToken(), ListenerToolset.RelayToCaretakerName, new Dictionary<string, object?> { [argumentName] = Generated.NewMessageText() });
        var toolCall = OrchestratorRunner.ToolCallOf(new ToolApprovalRequestContent(Generated.NewLettersOnlyToken(), call));
        var reason = Generated.NewMessageText();

        // Act
        var response = OrchestratorRunner.ResponseOf(toolCall, approved, reason);

        // Assert
        Assert.Equal((approved, reason, call.CallId), (response.Approved, response.Reason, (response.ToolCall as FunctionCallContent)?.CallId));
    }
}
