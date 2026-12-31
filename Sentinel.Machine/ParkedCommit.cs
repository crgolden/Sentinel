namespace Sentinel.Machine;

using System.Text.Json;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ParkedCommit(string Id, string Message, bool Ready, DateTimeOffset WrittenAt, DateTimeOffset? LandedAt, JsonElement Detail)
{
    internal const string CheckoutName = "checkout";

    internal string? Checkout() =>
        Detail.ValueKind == JsonValueKind.Object && Detail.TryGetProperty(CheckoutName, out var checkout) && checkout.ValueKind == JsonValueKind.String
            ? checkout.GetString()
            : null;
}
