namespace Sentinel.Listeners.Caretaker;

public sealed record FollowUp(string Name, string Body, DateTimeOffset DueAt);
