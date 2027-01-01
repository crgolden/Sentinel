namespace Sentinel.Listeners.Caretaker;

public sealed record CaretakerOptions(
    int Lanes,
    int OperatorLanes,
    TimeSpan Poll,
    TimeSpan Silence,
    int MaxAttempts,
    TimeSpan RetryDelay,
    TimeSpan AnswerDelay,
    TimeSpan History,
    long MaxRequestBytes);
