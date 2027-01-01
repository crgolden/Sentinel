namespace Sentinel.Machine;

using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;

public sealed class CommandProgram(IOptions<SessionCommandOptions> options, TimeProvider timeProvider) : ICommandProgram
{
    internal const string NotConfigured = "This machine is not set up to carry out commands.";

    internal const char Unstorable = '\0';

    internal const char Blank = ' ';

    private const string NoAnswer = "The program did not answer within {0} seconds and was ended.";

    public async Task<CommandReport> RunAsync(TakenCommand command, CancellationToken cancellationToken)
    {
        if (options.Value.Command.Count == 0)
        {
            return new CommandReport(CommandOutcome.Refused, NotConfigured);
        }

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.AnswerSeconds), timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);
        try
        {
            var request = JsonSerializer.Serialize(new { command.Id, command.SessionId, command.Action, command.Message }, JsonSerializerOptions.Web);
            return Report(await ProgramOutput.ReadAsync(options.Value, request, either.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new CommandReport(CommandOutcome.Failed, string.Format(CultureInfo.InvariantCulture, NoAnswer, options.Value.AnswerSeconds));
        }
    }

    internal static CommandReport Report(string output)
    {
        var report = JsonSerializer.Deserialize<CommandReport>(output, JsonSerializerOptions.Web) ?? throw new JsonException("The program printed no outcome.");
        return report with { Detail = report.Detail?.Replace(Unstorable, Blank) };
    }
}
