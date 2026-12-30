namespace Sentinel.Tests.Unit;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

[Trait("Category", "Unit")]
public sealed class AuthorizationPoliciesTests
{
    [Fact]
    public void OperatorId_GuidSubject_ReturnsTheGuid()
    {
        // Arrange
        var operatorId = Generated.NewUserId();
        var principal = Principal(new Claim(JwtRegisteredClaimNames.Sub, operatorId.ToString()));

        // Act
        var actual = AuthorizationPolicies.OperatorId(principal);

        // Assert
        Assert.Equal(operatorId, actual);
    }

    [Fact]
    public void OperatorId_NonGuidSubject_ReturnsNull()
    {
        // Arrange
        var principal = Principal(new Claim(JwtRegisteredClaimNames.Sub, Generated.NewLettersOnlyToken()));

        // Act
        var actual = AuthorizationPolicies.OperatorId(principal);

        // Assert
        Assert.Null(actual);
    }

    [Fact]
    public void IsOperator_SubjectAndOperatorRole_ReturnsTrue()
    {
        // Arrange
        var principal = Principal(
            new Claim(JwtRegisteredClaimNames.Sub, Generated.NewUserId().ToString()),
            new Claim(AuthorizationPolicies.RoleClaimType, AuthorizationPolicies.OperatorRole));

        // Act
        var actual = AuthorizationPolicies.IsOperator(principal);

        // Assert
        Assert.True(actual);
    }

    [Fact]
    public void IsOperator_SubjectWithAnotherRole_ReturnsFalse()
    {
        // Arrange
        var principal = Principal(
            new Claim(JwtRegisteredClaimNames.Sub, Generated.NewUserId().ToString()),
            new Claim(AuthorizationPolicies.RoleClaimType, Generated.NewLettersOnlyToken()));

        // Act
        var actual = AuthorizationPolicies.IsOperator(principal);

        // Assert
        Assert.False(actual);
    }

    [Fact]
    public void IsMachine_ListedClientWithTheScope_ReturnsTrue()
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        var principal = Principal(
            new Claim(AuthorizationPolicies.ClientIdClaimType, machineId),
            new Claim(AuthorizationPolicies.ScopeClaimType, AuthorizationPolicies.SessionsScope));

        // Act
        var actual = AuthorizationPolicies.IsMachine(principal, [machineId]);

        // Assert
        Assert.True(actual);
    }

    [Fact]
    public void IsMachine_UnlistedClient_ReturnsFalse()
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        var principal = Principal(
            new Claim(AuthorizationPolicies.ClientIdClaimType, machineId),
            new Claim(AuthorizationPolicies.ScopeClaimType, AuthorizationPolicies.SessionsScope));

        // Act
        var actual = AuthorizationPolicies.IsMachine(principal, [Generated.NewLettersOnlyToken()]);

        // Assert
        Assert.False(actual);
    }

    [Fact]
    public void IsMachine_ListedClientWithAnotherScope_ReturnsFalse()
    {
        // Arrange
        var machineId = Generated.NewLettersOnlyToken();
        var principal = Principal(
            new Claim(AuthorizationPolicies.ClientIdClaimType, machineId),
            new Claim(AuthorizationPolicies.ScopeClaimType, Generated.NewLettersOnlyToken()));

        // Act
        var actual = AuthorizationPolicies.IsMachine(principal, [machineId]);

        // Assert
        Assert.False(actual);
    }

    [Fact]
    public void Constants_MatchTheIdentityRegistration()
    {
        // Arrange
        string[] registration = ["sentinel.operator", "sentinel", "role", "sessions"];

        // Act
        string[] constants = [AuthorizationPolicies.OperatorRole, AuthorizationPolicies.SentinelIdentityScope, AuthorizationPolicies.RoleClaimType, AuthorizationPolicies.SessionsScope];

        // Assert
        Assert.Equal(registration, constants);
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, Generated.NewLettersOnlyToken()));
}
