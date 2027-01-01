namespace Sentinel.Listeners.Caretaker;

using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;

public sealed class ProgramRuns(TimeProvider timeProvider, IOptions<RunOptions> options, IReadOnlyList<Schedule> schedules) : IAgentRuns
{
    private const string NoProgram = $"'{nameof(RunOptions)}:{nameof(RunOptions.Command)}' names no program.";

    private const string OverLimit = "The run was stopped because it took longer than {0:c}.";

    private const string CheckRefused = "The run said it was finished, but the check of schedule '{0}' did not pass: {1}";

    public async Task<RunOutcome> RunAsync(RunRequest request, CancellationToken cancellationToken)
    {
        if (options.Value.Command.Count == 0)
        {
            return RunOutcome.Failed(NoProgram);
        }

        var ran = await RunAsync(options.Value.Command, request, cancellationToken);
        var outcome = ran.Output is { } output ? Outcome(output) : RunOutcome.Failed(ran.Error);
        return outcome.Kind == RunOutcomeKind.Completed ? await CheckedAsync(outcome, request, cancellationToken) : outcome;
    }

    internal static RunOutcome Outcome(string output)
    {
        var outcome = JsonSerializer.Deserialize<RunOutcome>(output, CaretakerJson.Options) ?? throw new JsonException("The program printed no outcome.");
        return outcome.Kind == RunOutcomeKind.Waiting && string.IsNullOrWhiteSpace(outcome.Question)
            ? throw new JsonException("The program printed a waiting outcome that names no question.")
            : outcome;
    }

    private async Task<RunOutcome> CheckedAsync(RunOutcome outcome, RunRequest request, CancellationToken cancellationToken)
    {
        var schedule = schedules.FirstOrDefault(known => string.Equals(known.Name, request.Schedule, StringComparison.Ordinal));
        if (schedule is null || schedule.Check.Count == 0)
        {
            return outcome;
        }

        var check = await RunAsync(schedule.Check, request, cancellationToken);
        return check.Output is not null
            ? outcome
            : outcome with { Kind = RunOutcomeKind.Failed, Failure = string.Format(CultureInfo.InvariantCulture, CheckRefused, schedule.Name, check.Error) };
    }

    private async Task<ProgramResult> RunAsync(IReadOnlyList<string> command, RunRequest request, CancellationToken cancellationToken)
    {
        using var process = AgentProcess.Start(command, options.Value);
        using var limit = new CancellationTokenSource(options.Value.Limit, timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);
        try
        {
            var output = process.Output.ReadToEndAsync(either.Token);
            var error = process.Error.ReadToEndAsync(either.Token);
            await process.Input.WriteAsync(JsonSerializer.Serialize(request, CaretakerJson.Options).AsMemory(), either.Token);
            process.Input.Close();
            var succeeded = await process.ExitAsync(either.Token) == 0;
            var printed = await output;
            return new ProgramResult(succeeded ? printed : null, await error);
        }
        catch (OperationCanceledException)
        {
            await process.EndAsync();
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return new ProgramResult(null, string.Format(CultureInfo.InvariantCulture, OverLimit, options.Value.Limit));
        }
    }
}
