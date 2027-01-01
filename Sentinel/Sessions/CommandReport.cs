namespace Sentinel.Sessions;

public sealed record CommandReport(CommandOutcome Outcome, string? Detail);
