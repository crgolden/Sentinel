namespace Sentinel.Sessions;

using Microsoft.Extensions.Caching.Memory;

public sealed class CarriedSessions(IMemoryCache cache)
{
    private static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(1);

    public Guid Keep(SessionDetail session)
    {
        var token = Guid.NewGuid();
        cache.Set(token, session, KeptFor);
        return token;
    }

    public SessionDetail? Take(Guid? token)
    {
        if (token is not { } kept || !cache.TryGetValue(kept, out SessionDetail? session))
        {
            return null;
        }

        cache.Remove(kept);
        return session;
    }
}
