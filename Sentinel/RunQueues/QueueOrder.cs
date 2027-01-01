namespace Sentinel.RunQueues;

internal static class QueueOrder
{
    internal static IReadOnlyList<string> After(IReadOnlyList<string> sessionIds, string sessionId, QueueMove move)
    {
        List<string> order = [.. sessionIds];
        var from = order.IndexOf(sessionId);
        if (from < 0)
        {
            return order;
        }

        order.RemoveAt(from);
        order.Insert(Math.Clamp(Target(from, move), 0, order.Count), sessionId);
        return order;
    }

    private static int Target(int from, QueueMove move) => move switch
    {
        QueueMove.Up => from - 1,
        QueueMove.Down => from + 1,
        _ => 0,
    };
}
