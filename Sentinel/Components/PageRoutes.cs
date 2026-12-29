namespace Sentinel.Components;

public static class PageRoutes
{
    public const string Approvals = "approvals";

    public const string Logout = "logout";

    public const string ListenersPrefix = "listeners/";

    public static string Listener(string listenerId) => $"{ListenersPrefix}{listenerId}";
}
