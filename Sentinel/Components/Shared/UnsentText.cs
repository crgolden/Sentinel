namespace Sentinel.Components.Shared;

using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;

public sealed class UnsentText(ProtectedLocalStorage storage)
{
    private const string KeyPrefix = "sentinel-unsent";

    public static string Key(params string[] parts) => Join(':', [KeyPrefix, .. parts]);

    public async Task<string?> FindAsync(string key)
    {
        try
        {
            return (await storage.GetAsync<string>(key)).Value;
        }
        catch (Exception ex) when (ex is CryptographicException or JSException)
        {
            return null;
        }
    }

    public async Task KeepAsync(string key, string? text)
    {
        try
        {
            await (IsNullOrWhiteSpace(text) ? storage.DeleteAsync(key) : storage.SetAsync(key, text));
        }
        catch (JSException ex)
        {
            Activity.Current?.AddException(ex);
        }
    }
}
