using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Microsoft.IdentityModel.Tokens;

namespace West94.ProxyManager.API.Tests.Helpers;

/// <summary>
/// Generates self-signed JWT bearer tokens for integration tests.
/// The TestWebAppFactory configures the API to accept tokens signed with this factory's key.
/// </summary>
public static class TestJwtFactory
{
    public const string TestIssuer = "https://test-issuer";
    public const string TestAudience = "test-audience";

    // Minimum 32-byte key required for HMAC-SHA256
    private static readonly SymmetricSecurityKey SigningKey =
        new(Encoding.UTF8.GetBytes("test-signing-key-that-is-at-least-32-bytes-long!"));

    public static SecurityKey GetSigningKey() => SigningKey;

    /// <summary>The admin group the API's <c>Admin</c> policy requires by default.</summary>
    public const string AdminGroup = "proxy-admins";

    /// <summary>
    /// Creates a signed JWT with the given subject, an optional <c>preferred_username</c>, and one
    /// <c>groups</c> claim per group (serialized as a JSON array when there are several).
    /// </summary>
    public static string CreateToken(string sub = "test-user", string? username = null, params string[] groups)
    {
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, sub),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        ];
        if (username is not null)
            claims.Add(new Claim("preferred_username", username));
        claims.AddRange(groups.Select(g => new Claim("groups", g)));

        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
