namespace Sentinel.Listeners.Caretaker;

public interface IAgentRuns
{
    Task<RunOutcome> RunAsync(RunRequest request, CancellationToken cancellationToken);
}
