using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Plates.Api.Data;

namespace Plates.Api.Accounts;

public sealed class TokenIssuer(IOptions<JwtSettings> settings, TimeProvider timeProvider)
{
    public (string Token, DateTimeOffset ExpiresAt) Issue(User user, IEnumerable<string> roles)
    {
        var jwt = settings.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now + jwt.Lifetime;

        var claims = new Dictionary<string, object>
        {
            [JwtClaims.UserId] = user.Id.ToString(),
            [JwtClaims.Name] = user.DisplayName,
            [JwtClaims.Role] = roles.ToArray(),
        };
        if (user.TenantId is { } tenantId)
        {
            claims[JwtClaims.TenantId] = tenantId.ToString();
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(jwt.SecurityKey, SecurityAlgorithms.HmacSha256),
        });

        return (token, expiresAt);
    }
}
