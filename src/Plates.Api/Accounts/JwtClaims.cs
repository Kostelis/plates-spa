namespace Plates.Api.Accounts;

/// <summary>Claim names in the Plates JWT. Inbound claim mapping is off, so they arrive as written.</summary>
public static class JwtClaims
{
    public const string UserId = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string TenantId = "tenant_id";
}
