namespace Sentinel.Listeners.Caretaker;

public sealed record NewEvent(string Source, string SourceId, string Body)
{
    public string? ConversationId { get; init; }

    public Guid? RequestedBy { get; init; }
}
