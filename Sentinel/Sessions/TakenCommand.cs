namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record TakenCommand(Guid Id, string SessionId, CommandAction Action, string? Message, bool Interrupted);
