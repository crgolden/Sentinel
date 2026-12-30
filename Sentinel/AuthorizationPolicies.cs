namespace Sentinel;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

internal static class AuthorizationPolicies
{
    internal const string Operator = nameof(Operator);

    internal const string Sessions = nameof(Sessions);

    internal const string RoleClaimType = "role";

    internal const string ScopeClaimType = "scope";

    internal const string ClientIdClaimType = "client_id";

    internal const string OperatorRole = "sentinel.operator";

    internal const string SentinelIdentityScope = "sentinel";

    internal const string SessionsScope = "sessions";

    internal static Guid? OperatorId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var operatorId) ? operatorId : null;

    internal static string? MachineId(ClaimsPrincipal principal) =>
        principal.FindFirst(ClientIdClaimType)?.Value;

    internal static bool IsOperator(ClaimsPrincipal principal) =>
        OperatorId(principal) is not null && principal.HasClaim(RoleClaimType, OperatorRole);

    internal static bool IsMachine(ClaimsPrincipal principal, IReadOnlyCollection<string> machineClients) =>
        principal.HasClaim(ScopeClaimType, SessionsScope)
        && MachineId(principal) is { } machineId
        && machineClients.Contains(machineId, StringComparer.Ordinal);
}
