namespace Sentinel.Listeners.Caretaker;

using System.Security.Cryptography;
using System.Text;

public sealed class EventSources
{
    private readonly IReadOnlyList<(string Name, byte[] KeyHash)> _sources;

    public EventSources(IReadOnlyDictionary<string, string> keyHashes)
    {
        if (keyHashes.Keys.FirstOrDefault(name => name is EventSource.Operator or EventSource.Timer or EventSource.FollowUp) is { } reserved)
        {
            throw new InvalidOperationException($"'{SettingKeys.EventSources}' names '{reserved}', which only the service itself may use.");
        }

        _sources = [.. keyHashes.Select(source => (source.Key, Convert.FromHexString(source.Value)))];
    }

    internal string? NameOf(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return _sources.FirstOrDefault(source => CryptographicOperations.FixedTimeEquals(source.KeyHash, hash)).Name;
    }
}
