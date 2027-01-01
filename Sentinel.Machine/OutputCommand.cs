namespace Sentinel.Machine;

public sealed class OutputCommand(OutputOptions options) : IOutputSource
{
    public Task<string> ReadAsync(CancellationToken cancellationToken) => ProgramOutput.ReadAsync(options, null, cancellationToken);
}
