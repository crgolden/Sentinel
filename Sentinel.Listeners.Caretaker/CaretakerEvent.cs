namespace Sentinel.Listeners.Caretaker;

public sealed record CaretakerEvent(
    long Id,
    string Source,
    string SourceId,
    string Body,
    Guid SessionId,
    EventState State,
    int Attempts,
    DateTimeOffset? FinishedAt,
    string? QuestionId,
    string? Reply,
    string? Failure,
    DateTimeOffset ReceivedAt);
