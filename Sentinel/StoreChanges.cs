namespace Sentinel;

public sealed class StoreChanges
{
    public event Action<StoreChange>? Changed;

    internal void Announce(StoreArea area, string id) => Changed?.Invoke(new StoreChange(area, id));
}
