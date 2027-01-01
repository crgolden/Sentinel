namespace Sentinel.Machine;

using System.Globalization;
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

        var written = await ProgramOutput.ReadAsync(
            Environment.ExpandEnvironmentVariables(options.Value.Path),
            [InFolder, checkout, Setting, NoFileMonitor, Log, OnOrigin, $"{Since}{since.ToString(RoundTripFormat, CultureInfo.InvariantCulture)}", WholeMessages],
            cancellationToken);
        var expected = Plain(message);
        return written.Split(MessageEnd).Any(landed => string.Equals(Plain(landed), expected, StringComparison.Ordinal));
    }

    private static string Plain(string message) => message.Replace(WindowsNewline, Newline, StringComparison.Ordinal).Trim();
}
