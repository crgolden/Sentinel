namespace Sentinel.Listeners.Caretaker;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record RunRequest(long EventId, Guid SessionId, string Source, string Body, int Attempt, string? AnsweredQuestion, string? Failure)
{
    public string? Schedule { get; init; }

    public DateTimeOffset ReceivedAt { get; init; }
}
