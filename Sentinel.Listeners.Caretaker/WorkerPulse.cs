namespace Sentinel.Listeners.Caretaker;

using Microsoft.Extensions.Options;

public sealed class WorkerPulse(TimeProvider timeProvider, IOptions<CaretakerOptions> options)
{
    private long _lastBeat = timeProvider.GetTimestamp();

    internal bool IsSilent => Silence > options.Value.Silence;

    internal TimeSpan Silence => timeProvider.GetElapsedTime(Volatile.Read(ref _lastBeat));

    internal void Beat() => Volatile.Write(ref _lastBeat, timeProvider.GetTimestamp());
}
