namespace Sentinel.Machine;

public sealed record ReportFile(string SessionId, string Id, string Version)
{
    internal string Key => $"{SessionId}/{Id}";
}
