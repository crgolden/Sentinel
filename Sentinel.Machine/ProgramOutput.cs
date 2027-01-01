namespace Sentinel.Machine;

using System.Diagnostics;
using System.Text;

internal static class ProgramOutput
{
    private static readonly UTF8Encoding Utf8 = new(false);

    internal static Task<string> ReadAsync(string program, IEnumerable<string> arguments, CancellationToken cancellationToken) =>
        ReadAsync(StartInfo(program, arguments), null, cancellationToken);

    internal static Task<string> ReadAsync(ProgramOptions options, string? input, CancellationToken cancellationToken)
    {
        string[] command = [.. options.Command.Select(Environment.ExpandEnvironmentVariables)];
        var start = StartInfo(command[0], command[1..]);
        foreach (var (name, value) in options.Environment)
        {
            start.Environment[name] = Environment.ExpandEnvironmentVariables(value);
        }

        return ReadAsync(start, input, cancellationToken);
    }

    private static ProcessStartInfo StartInfo(string program, IEnumerable<string> arguments) => new(program, arguments)
    {
        CreateNoWindow = true,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardInputEncoding = Utf8,
        StandardOutputEncoding = Utf8,
        StandardErrorEncoding = Utf8,
    };

    private static async Task<string> ReadAsync(ProcessStartInfo start, string? input, CancellationToken cancellationToken)
    {
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"'{start.FileName}' did not start.");
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.StandardInput.WriteAsync(input.AsMemory(), cancellationToken);
            process.StandardInput.Close();
            await process.WaitForExitAsync(cancellationToken);
            return process.ExitCode == 0
                ? await output
                : throw new InvalidOperationException($"'{start.FileName}' failed: {await error}");
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
    }
}
