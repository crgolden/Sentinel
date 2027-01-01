namespace Sentinel.Listeners.Caretaker;

using System.Collections.Concurrent;
using System.Globalization;
using A2A;
using Microsoft.Extensions.Options;

public sealed class OperatorMessages(IEventStore store, RunningEvents running, TimeProvider timeProvider, IOptions<CaretakerOptions> options, IOptions<TextOptions> text) : IAgentHandler
{
    internal const string OperatorMetadataKey = "sentinel.operator";

    private readonly ConcurrentDictionary<string, long> _events = new(StringComparer.Ordinal);

    public async Task ExecuteAsync(RequestContext context, AgentEventQueue eventQueue, CancellationToken cancellationToken)
    {
        var updater = new TaskUpdater(eventQueue, context.TaskId, context.ContextId);
        var message = string.Concat(context.Message.Parts.Select(part => part.Text));
        if (string.IsNullOrWhiteSpace(message))
        {
            await updater.RejectAsync(cancellationToken: cancellationToken);
            return;
        }

        var id = await store.AddAsync(
            new NewEvent(EventSource.Operator, context.Message.MessageId, message) { ConversationId = context.ContextId, RequestedBy = OperatorOf(context) },
            cancellationToken);
        _events[context.TaskId] = id;
        await updater.SubmitAsync(cancellationToken: cancellationToken);
        await updater.StartWorkAsync(cancellationToken: cancellationToken);
        await FollowAsync(id, context, updater, cancellationToken);
        _events.TryRemove(context.TaskId, out _);
    }

    public async Task CancelAsync(RequestContext context, AgentEventQueue eventQueue, CancellationToken cancellationToken)
    {
        if (_events.TryRemove(context.TaskId, out var id))
        {
            await store.CancelAsync(id, cancellationToken);
            running.Cancel(id);
        }

        await new TaskUpdater(eventQueue, context.TaskId, context.ContextId).CancelAsync(cancellationToken: cancellationToken);
    }

    private static Guid? OperatorOf(RequestContext context) =>
        context.Metadata is { } metadata && metadata.TryGetValue(OperatorMetadataKey, out var value) && Guid.TryParse(value.ToString(), out var operatorId)
            ? operatorId
            : null;

    private static Message Reply(RequestContext context, string reply) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        Role = Role.Agent,
        ContextId = context.ContextId,
        TaskId = context.TaskId,
        Parts = [Part.FromText(reply)],
    };

    private async Task FollowAsync(long id, RequestContext context, TaskUpdater updater, CancellationToken cancellationToken)
    {
        string? toldOf = null;
        while (true)
        {
            var followed = await store.FindAsync(id, cancellationToken);
            switch (followed.State)
            {
                case EventState.Completed:
                    await updater.AddArtifactAsync([Part.FromText(string.IsNullOrWhiteSpace(followed.Reply) ? text.Value.NoReply : followed.Reply)], cancellationToken: cancellationToken);
                    await updater.CompleteAsync(cancellationToken: cancellationToken);
                    return;
                case EventState.Failed:
                    await updater.FailAsync(Reply(context, string.Format(CultureInfo.InvariantCulture, text.Value.Failed, followed.Failure)), cancellationToken: cancellationToken);
                    return;
                case EventState.Cancelled:
                    return;
                case EventState.Waiting when !string.Equals(followed.QuestionId, toldOf, StringComparison.Ordinal):
                    toldOf = followed.QuestionId;
                    await updater.StartWorkAsync(Reply(context, string.Format(CultureInfo.InvariantCulture, text.Value.Waiting, toldOf)), cancellationToken: cancellationToken);
                    break;
            }

            await Task.Delay(options.Value.Poll, timeProvider, cancellationToken);
        }
    }
}
