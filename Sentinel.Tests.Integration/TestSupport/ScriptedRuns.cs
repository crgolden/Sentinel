namespace Sentinel.Tests.Integration.TestSupport;

using Sentinel.Listeners.Caretaker;

internal sealed class ScriptedRuns : IAgentRuns
{
    internal Func<RunRequest, CancellationToken, Task<RunOutcome>> Script { get; set; } =
        (request, _) => Task.FromResult(new RunOutcome { Kind = RunOutcomeKind.Completed, Reply = request.Body });

    public Task<RunOutcome> RunAsync(RunRequest request, CancellationToken cancellationToken) => Script(request, cancellationToken);
}
