namespace Sentinel.Tests.Integration.TestSupport;

using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

public sealed class MachineTokens : IDisposable
{
    private readonly RSA _rsa = RSA.Create();
    private readonly string _issuer = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri.AbsoluteUri;
    private readonly RsaSecurityKey _key;

    public MachineTokens()
    {
        _key = new RsaSecurityKey(_rsa) { KeyId = Generated.NewLettersOnlyToken() };
    }

    public void Dispose() => _rsa.Dispose();

    internal void Trust(JwtBearerOptions options)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = _issuer };
        configuration.SigningKeys.Add(_key);
        options.Configuration = configuration;
    }

    internal AuthenticationHeaderValue Bearer(string clientId, string scope)
    {
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Subject = new ClaimsIdentity([new Claim(AuthorizationPolicies.ClientIdClaimType, clientId), new Claim(AuthorizationPolicies.ScopeClaimType, scope)]),
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256),
        });
        return new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, token);
    }
}
