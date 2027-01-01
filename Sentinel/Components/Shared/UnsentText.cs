namespace Sentinel.Components.Shared;

using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;

public sealed class UnsentText(ProtectedLocalStorage storage, IJSRuntime browser)
{
    public const string ResumeBox = "resume";

    public const string StartBox = "start";

    public const string ChatBox = "chat";

    public const string ApprovalBox = "approval";

    private const string KeyPrefix = "sentinel-unsent";

    public static string Key(params string[] parts) => Join(':', [KeyPrefix, .. parts]);

    public async Task<string?> FindAsync(string key)
    {
        try
        {
            return await browser.InvokeAsync<string?>(BrowserFunctions.FindTyped, key) ?? (await storage.GetAsync<string>(key)).Value;
        }
        catch (Exception ex) when (ex is CryptographicException or JSException)
        {
            return null;
        }
    }

    public async Task KeepAsync(string key, string text)
    {
        try
        {
            await storage.SetAsync(key, text);
        }
        catch (JSException ex)
        {
            Activity.Current?.AddException(ex);
        }
    }

    public async Task ForgetAsync(string key)
    {
        try
        {
            await storage.DeleteAsync(key);
            await browser.InvokeVoidAsync(BrowserFunctions.ForgetTyped, key);
        }
        catch (JSException ex)
        {
            Activity.Current?.AddException(ex);
        }
    }
}
