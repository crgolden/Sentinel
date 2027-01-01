namespace Sentinel.Machine;

public interface ICommandProgram
{
    Task<CommandReport> RunAsync(TakenCommand command, CancellationToken cancellationToken);
}
