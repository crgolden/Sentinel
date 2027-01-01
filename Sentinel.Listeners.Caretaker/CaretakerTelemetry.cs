namespace Sentinel.Listeners.Caretaker;

using System.Diagnostics;
using System.Diagnostics.Metrics;

public sealed class CaretakerTelemetry : IDisposable
{
    internal const string SourceName = "Sentinel.Caretaker";

    internal const string RunCounterName = "caretaker.runs";

    internal const string WorkerFailureCounterName = "caretaker.worker.failures";

    internal const string CompanionEndCounterName = "caretaker.companion.ends";

    internal const string UpstreamCounterName = "caretaker.upstream.calls";

    internal const string SilenceGaugeName = "caretaker.worker.silence";

    internal const string UpstreamTagName = "upstream";

    internal const string StatusTagName = "http.response.status_code";

    internal const string OutcomeTagName = "outcome";

    internal const string CancelledOutcome = "cancelled";

    private const string RunActivityName = "caretaker.run";

    private const string CompanionActivityName = "caretaker.companion";

    private const string UpstreamActivityName = "caretaker.upstream";

    private const string MethodTagName = "http.request.method";

    private const string PathTagName = "url.path";

    private const string EventTagName = "caretaker.event";

    private const string SourceTagName = "source";

    private const string SessionTagName = "session.id";

    private const string ExceptionTypeTagName = "exception.type";

    private const string SecondsUnit = "s";

    private readonly ActivitySource _activitySource = new(SourceName);
    private readonly Counter<long> _runs;
    private readonly Counter<long> _workerFailures;
    private readonly Counter<long> _companionEnds;
    private readonly Counter<long> _upstreamCalls;

    public CaretakerTelemetry(IMeterFactory meterFactory, WorkerPulse pulse)
    {
        var meter = meterFactory.Create(SourceName);
        _runs = meter.CreateCounter<long>(RunCounterName);
        _workerFailures = meter.CreateCounter<long>(WorkerFailureCounterName);
        _companionEnds = meter.CreateCounter<long>(CompanionEndCounterName);
        _upstreamCalls = meter.CreateCounter<long>(UpstreamCounterName);
        meter.CreateObservableGauge(SilenceGaugeName, () => (long)pulse.Silence.TotalSeconds, SecondsUnit);
    }

    public void Dispose() => _activitySource.Dispose();

    internal Activity? StartRun(CaretakerEvent claimed) =>
        _activitySource.CreateActivity(RunActivityName, ActivityKind.Internal)?
            .SetTag(EventTagName, claimed.Id)
            .SetTag(SourceTagName, claimed.Source)
            .SetTag(SessionTagName, claimed.SessionId.ToString())
            .Start();

    internal void RunEnded(Activity? activity, CaretakerEvent claimed, RunOutcome? outcome)
    {
        var name = outcome is null ? CancelledOutcome : PostgresCommands.Name(outcome.Kind);
        activity?.SetTag(OutcomeTagName, name);
        if (outcome?.Kind == RunOutcomeKind.Failed)
        {
            activity?.SetStatus(ActivityStatusCode.Error, outcome.Failure);
        }

        _runs.Add(1, new TagList { { SourceTagName, claimed.Source }, { OutcomeTagName, name } });
    }

    internal Activity? StartUpstreamCall(HttpRequest request, string? upstream) =>
        _activitySource.CreateActivity(UpstreamActivityName, ActivityKind.Client)?
            .SetTag(UpstreamTagName, upstream)
            .SetTag(MethodTagName, request.Method)
            .SetTag(PathTagName, request.Path.Value)
            .Start();

    internal void UpstreamCallEnded(Activity? activity, string? upstream, int status)
    {
        activity?.SetTag(StatusTagName, status);
        if (status >= StatusCodes.Status400BadRequest)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
        }

        _upstreamCalls.Add(1, new TagList { { UpstreamTagName, upstream }, { StatusTagName, status } });
    }

    internal void CompanionEnded(Exception exception)
    {
        using var activity = _activitySource.CreateActivity(CompanionActivityName, ActivityKind.Internal)?.Start();
        activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity?.AddException(exception);
        _companionEnds.Add(1);
    }

    internal void WorkerFailed(Exception exception)
    {
        Activity.Current?.AddException(exception);
        _workerFailures.Add(1, new TagList { { ExceptionTypeTagName, exception.GetType().FullName } });
    }
}
