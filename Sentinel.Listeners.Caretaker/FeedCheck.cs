namespace Sentinel.Listeners.Caretaker;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record FeedCheck(string Name, FeedHealth Health, string? Detail, DateTimeOffset CheckedAt);
