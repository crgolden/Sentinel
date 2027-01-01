namespace Sentinel.Machine;

using System.Net;
using Microsoft.Extensions.Options;

public sealed class RunQueueCarrier(IRunQueueApi api, IRunQueueFiles files, TimeProvider timeProvider, IOptions<RunQueueOptions> options) : IDisposable
{
    private readonly SemaphoreSlim _turn = new(1, 1);

    private volatile bool _behind = true;

    internal bool Behind => _behind;

    public void Dispose() => _turn.Dispose();

    public async Task<RunQueueAnswer> SendAsync(RunQueueRequest request, CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken);
        try
        {
            var state = await files.ReadStateAsync(cancellationToken);
            var before = state.Expected.Next?.SessionId;
            var answer = await CarryAsync(state with { Unsent = state.Unsent.Add(request.ToAction(timeProvider.GetUtcNow())) }, cancellationToken);
            if (answer.Queue?.Next is { } next && !string.Equals(next.SessionId, before, StringComparison.Ordinal))
            {
                await files.WriteTurnAsync(next, cancellationToken);
            }

            return answer;
        }
        finally
        {
            _turn.Release();
        }
    }

    public async Task<string?> RefreshAsync(CancellationToken cancellationToken) =>
        (await SendAsync(RunQueueRequest.List, cancellationToken)).Failure;

    private async Task<RunQueueAnswer> CarryAsync(RunQueueState state, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.AnswerSeconds), timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);
        string? failure = null;
        try
        {
            while (!state.Unsent.IsEmpty)
            {
                (state, failure) = await SendFirstAsync(state, either.Token);
            }

            _behind = false;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _behind = true;
            failure = ex.Message;
            state = state with { Unsent = state.Unsent.RemoveAll(action => action.Kind == RunQueueActionKind.List) };
        }

        await files.WriteStateAsync(state, cancellationToken);
        return new RunQueueAnswer(state.Expected, failure);
    }

    private async Task<(RunQueueState State, string? Refusal)> SendFirstAsync(RunQueueState state, CancellationToken cancellationToken)
    {
        var rest = state.Unsent.RemoveAt(0);
        try
        {
            return (new RunQueueState(await api.SendAsync(state.Unsent[0], cancellationToken), rest), null);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            return (state with { Unsent = rest }, ex.Message);
        }
    }
}
