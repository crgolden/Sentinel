namespace Sentinel.Machine;

public sealed record TakenCommand(Guid Id, string SessionId, string Action, string? Message, bool Interrupted);
