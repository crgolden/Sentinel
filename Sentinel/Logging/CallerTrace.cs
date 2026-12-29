namespace Sentinel.Logging;

using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

internal static class CallerTrace
{
    internal const string UserTagName = "enduser.id";

    internal static void Tag(Activity? activity, ClaimsPrincipal user) =>
        activity?.SetTag(UserTagName, user.FindFirstValue(JwtRegisteredClaimNames.Sub));
}
