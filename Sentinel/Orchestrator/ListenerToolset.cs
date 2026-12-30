namespace Sentinel.Orchestrator;

using System.ComponentModel;
using Microsoft.Extensions.AI;
using Sentinel.Conversations;
using Sentinel.Dispatch;
using Sentinel.Listeners;

public sealed class ListenerToolset(
    IListenerDirectory directory,
    IListenerRunner listenerRunner,
    OrchestratorOptions options,
    ConversationKey origin)
{
    public const string ListListenersName = "list_listeners";

    public const string AskListenerName = "ask_listener";

    public const string RelayToCaretakerName = "relay_to_caretaker";

    public const string ListenerIdArgument = "listenerId";

    public const string MessageArgument = "message";

    private const string ListenerIdDescription = "The id of the listener, from list_listeners.";

    private const string ListenerMessageDescription = "The message for the listener.";

    private const string CaretakerMessageDescription = "The message for the caretaker.";

    public IList<AITool> Create()
    {
        List<AITool> tools =
        [
            AIFunctionFactory.Create(ListListeners, ListListenersName, options.ListListenersDescription),
            AIFunctionFactory.Create(AskListenerAsync, AskListenerName, options.AskListenerDescription),
        ];
        if (directory.Listeners.Any(listener => listener.Definition.Kind == ListenerKind.Caretaker))
        {
            tools.Add(new ApprovalRequiredAIFunction(AIFunctionFactory.Create(RelayToCaretakerAsync, RelayToCaretakerName, options.RelayToCaretakerDescription)));
        }

        return tools;
    }

    public IReadOnlyList<ListenerSummary> ListListeners() =>
    [
        .. directory.Listeners.Select(listener => new ListenerSummary(
            listener.Id,
            listener.Definition.DisplayName,
            listener.Definition.Kind,
            listener.State,
            listener.Card?.Description,
            [.. (listener.Card?.Skills ?? []).Select(skill => skill.Name)])),
    ];

    public Task<ListenerToolResult> AskListenerAsync(
        [Description(ListenerIdDescription)] string listenerId,
        [Description(ListenerMessageDescription)] string message,
        CancellationToken cancellationToken)
    {
        var listener = directory.Find(listenerId);
        return listener is null || listener.Definition.Kind == ListenerKind.Caretaker
            ? Task.FromResult(new ListenerToolResult(listenerId, RunState.Failed, options.ListenerNotFound, null))
            : RunAsync(listenerId, message, cancellationToken);
    }

    public Task<ListenerToolResult> RelayToCaretakerAsync(
        [Description(CaretakerMessageDescription)] string message,
        CancellationToken cancellationToken)
    {
        var caretaker = directory.Listeners.FirstOrDefault(listener => listener.Definition.Kind == ListenerKind.Caretaker);
        return caretaker is null
            ? Task.FromResult(new ListenerToolResult(ListenerCatalog.OrchestratorTargetId, RunState.Failed, options.CaretakerNotConfigured, null))
            : RunAsync(caretaker.Id, message, cancellationToken);
    }

    private async Task<ListenerToolResult> RunAsync(string listenerId, string message, CancellationToken cancellationToken)
    {
        var conversation = new ConversationKey(origin.OperatorId, listenerId);
        var result = await listenerRunner.RunAsync(DispatchCommand.Message(conversation, message, origin), cancellationToken);
        return new ListenerToolResult(listenerId, result.State, result.Text, result.Approval?.Id);
    }
}
