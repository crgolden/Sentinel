namespace Sentinel.Listeners.Caretaker;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ReplyItem(string Id, string Title, string Kind, DateTimeOffset ProducedAt, string Text);
