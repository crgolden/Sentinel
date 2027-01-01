namespace Sentinel.Tests.Unit.TestSupport;

internal static class RunAccounts
{
    internal static Type? Refusal => OperatingSystem.IsWindows() ? null : typeof(PlatformNotSupportedException);
}
