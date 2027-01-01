namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record TimelineEntry(DateTimeOffset At, TimelineKind Kind, string Text);
