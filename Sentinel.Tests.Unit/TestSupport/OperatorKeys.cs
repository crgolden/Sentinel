namespace Sentinel.Tests.Unit.TestSupport;

using System.Security.Cryptography;

internal static class OperatorKeys
{
    internal static string NewPrivateKey()
    {
        using var key = RSA.Create();
        return Convert.ToBase64String(key.ExportPkcs8PrivateKey());
    }
}
