using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ClaimsModule.Persistence.Configurations;
using Microsoft.IdentityModel.Tokens;

namespace ClaimsModule.API.Authentication;

public sealed class MockBearerTokenIssuer
{
    public const string Issuer = "claims-module-assessment";
    public const string Audience = "claims-module-api";
    private readonly SigningCredentials credentials;

    public MockBearerTokenIssuer(string signingKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signingKey);
        var keyBytes = Encoding.UTF8.GetBytes(signingKey);
        if (keyBytes.Length < 32)
        {
            throw new ArgumentException("The JWT signing key must be at least 32 UTF-8 bytes.", nameof(signingKey));
        }

        credentials = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);
    }

    public static Guid GetUserId(string role) => role switch
    {
        ClaimRoles.Handler => Guid.Parse("c1000000-0000-0000-0000-000000000001"),
        ClaimRoles.Supervisor => Guid.Parse("c1000000-0000-0000-0000-000000000002"),
        ClaimRoles.Manager => Guid.Parse("c1000000-0000-0000-0000-000000000003"),
        _ => throw new ArgumentOutOfRangeException(nameof(role), "Unsupported mock role.")
    };

    public string CreateToken(string role)
    {
        if (!ClaimRoles.IsSupported(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), "Unsupported mock role.");
        }

        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims:
            [
                new Claim(JwtClaimNames.UserId, GetUserId(role).ToString()),
                new Claim(JwtClaimNames.Role, role),
                new Claim(JwtClaimNames.OrganisationId, ReferenceSeedData.OrganisationId.ToString())
            ],
            notBefore: now,
            expires: now.AddMinutes(15),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
