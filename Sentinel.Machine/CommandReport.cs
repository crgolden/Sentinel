namespace Sentinel.Machine;

public sealed record CommandReport(CommandOutcome Outcome, string? Detail);
