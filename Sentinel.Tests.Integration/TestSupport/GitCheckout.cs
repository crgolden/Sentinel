namespace Sentinel.Tests.Integration.TestSupport;

using System.Diagnostics;

internal sealed class GitCheckout : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    internal static string Git { get; } = (Environment.GetEnvironmentVariable("PATH") ?? throw new InvalidOperationException("PATH is not set."))
        .Split(Path.PathSeparator)
        .Select(folder => Path.Combine(folder, OperatingSystem.IsWindows() ? GitConstants.WindowsProgram : GitConstants.Program))
        .First(File.Exists);

    internal string Location => _folder.FullName;

    public void Dispose()
    {
        foreach (var file in _folder.EnumerateFiles(GitConstants.EveryFile, SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        _folder.Delete(true);
    }

    internal Task CreateAsync() => RunAsync(GitConstants.Init, GitConstants.Quiet);

    internal Task CommitAsync(string message) =>
        RunAsync(
            GitConstants.Setting,
            $"{GitConstants.UserName}{Generated.NewLettersOnlyToken()}",
            GitConstants.Setting,
            $"{GitConstants.UserEmail}{Generated.NewEmailAddress()}",
            GitConstants.Setting,
            GitConstants.Unsigned,
            GitConstants.Commit,
            GitConstants.Quiet,
            GitConstants.AllowEmpty,
            GitConstants.Message,
            message);

    internal Task PushAsync() => RunAsync(GitConstants.UpdateRef, GitConstants.OriginMain, GitConstants.Head);

    private async Task RunAsync(params string[] arguments)
    {
        using var process = Assert.IsType<Process>(Process.Start(new ProcessStartInfo(Git, [GitConstants.InFolder, Location, .. arguments]) { CreateNoWindow = true }));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(GitConstants.Succeeded, process.ExitCode);
    }
}
