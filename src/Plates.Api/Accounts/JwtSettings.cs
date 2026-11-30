using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Plates.Api.Accounts;

/// <summary>The <c>Jwt</c> configuration section. The signing key comes from user secrets or environment variables.</summary>
public sealed class JwtSettings
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "";

    public string Audience { get; set; } = "";

    public string SigningKey { get; set; } = "";

    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(8);

    public SymmetricSecurityKey SecurityKey => new(Encoding.UTF8.GetBytes(SigningKey));
}
