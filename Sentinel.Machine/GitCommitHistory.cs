namespace Sentinel.Machine;

using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;

public sealed class GitCommitHistory(IOptions<GitOptions> options) : ICommitHistory
{
    private const string Newline = "\n";
    private const string WindowsNewline = "\r\n";
    private const string RoundTripFormat = "O";
    private const char MessageEnd = '\0';
    private const string InFolder = "-C";
    private const string Setting = "-c";
    private const string NoFileMonitor = "core.fsmonitor=false";
    private const string Log = "log";
    private const string OnOrigin = "--remotes=origin";
    private const string Since = "--since=";
    private const string WholeMessages = "--format=%B%x00";

    public async Task<bool> OnOriginAsync(string checkout, string message, DateTimeOffset since, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(checkout))
        {
            return false;
        }

        var start = new ProcessStartInfo(Environment.ExpandEnvironmentVariables(options.Value.Path), [InFolder, checkout, Setting, NoFileMonitor, Log, OnOrigin, $"{Since}{since.ToString(RoundTripFormat, CultureInfo.InvariantCulture)}", WholeMessages])
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Git did not start.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git could not read the commits of '{checkout}': {await error}");
        }

        var expected = Plain(message);
        return (await output).Split(MessageEnd).Any(written => string.Equals(Plain(written), expected, StringComparison.Ordinal));
    }

    private static string Plain(string message) => message.Replace(WindowsNewline, Newline, StringComparison.Ordinal).Trim();
}
