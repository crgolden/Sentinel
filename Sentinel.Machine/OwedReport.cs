namespace Sentinel.Machine;

internal sealed record OwedReport(Guid CommandId, CommandReport Report);
