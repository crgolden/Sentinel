namespace Sentinel.Sessions;

public sealed record ListedReport(string SessionId, string MachineId, SessionReport Report);
