namespace Sentinel.Listeners.Caretaker;

using System.Diagnostics;
using System.Text;

internal sealed class AgentProcess : IDisposable
{
    private const string AccountNeedsWindows = $"'{nameof(RunOptions)}:{nameof(RunOptions.Account)}' works on Windows only.";

    private const string AccountHasItsOwnEnvironment = $"'{nameof(RunOptions)}:{nameof(RunOptions.Environment)}' cannot be combined with '{nameof(RunOptions.Account)}': set the variables for that account.";

    private static readonly UTF8Encoding Utf8 = new(false);

    private readonly Process _process;

    private readonly ProcessGroup? _group;

    private AgentProcess(Process process)
    {
        _process = process;
        _group = ProcessGroup.Of(process);
    }

    internal StreamWriter Input => _process.StandardInput;

    internal StreamReader Output => _process.StandardOutput;

    internal StreamReader Error => _process.StandardError;

    public void Dispose()
    {
        _group?.Dispose();
        _process.Dispose();
    }

    internal static AgentProcess Start(IReadOnlyList<string> command, RunOptions options) =>
        new(Process.Start(StartInfo(command, options)) ?? throw new InvalidOperationException($"'{command[0]}' did not start."));

    internal static ProcessStartInfo StartInfo(IReadOnlyList<string> command, RunOptions options)
    {
        string[] expanded = [.. command.Select(Environment.ExpandEnvironmentVariables)];
        var start = new ProcessStartInfo(expanded[0], expanded[1..])
        {
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        if (options.Account is { } account)
        {
            RunAs(start, account, options.Environment.Count);
            return start;
        }

        foreach (var (name, value) in options.Environment)
        {
            start.Environment[name] = Environment.ExpandEnvironmentVariables(value);
        }

        return start;
    }

    internal async Task<int> ExitAsync(CancellationToken cancellationToken)
    {
        await _process.WaitForExitAsync(cancellationToken);
        return _process.ExitCode;
    }

    internal Task EndAsync()
    {
        try
        {
            _process.Kill(true);
        }
        catch (AggregateException ex)
        {
            Activity.Current?.AddException(ex);
        }

        _group?.End();
        return _process.WaitForExitAsync(CancellationToken.None);
    }

    private static void RunAs(ProcessStartInfo start, RunAccount account, int variables)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(AccountNeedsWindows);
        }

        if (variables > 0)
        {
            throw new InvalidOperationException(AccountHasItsOwnEnvironment);
        }

        start.Domain = account.Domain;
        start.UserName = account.UserName;
        start.PasswordInClearText = account.Password;
        start.LoadUserProfile = true;
        start.WorkingDirectory = account.Folder;
    }
}
