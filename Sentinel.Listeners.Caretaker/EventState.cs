namespace Sentinel.Listeners.Caretaker;

public enum EventState
{
    Pending,
    Running,
    Waiting,
    Completed,
    Failed,
    Cancelled,
}
