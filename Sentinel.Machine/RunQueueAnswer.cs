namespace Sentinel.Machine;

public sealed record RunQueueAnswer(RunQueue? Queue, string? Failure);
