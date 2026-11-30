using System.Security.Claims;

namespace Plates.Api.Accounts;

/// <summary>
/// Who is calling and in which Gym, taken only from the JWT claims, never from the route or body.
/// <see cref="TenantId"/> is null for the platform administrator and anonymous requests.
/// </summary>
public sealed record GymContext(Guid? UserId, string DisplayName, IReadOnlySet<string> Roles, Guid? TenantId)
{
    public static readonly GymContext Anonymous = new(null, "", new HashSet<string>(), null);

    public static GymContext FromPrincipal(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return Anonymous;
        }

        return new GymContext(
            ParseGuid(principal.FindFirstValue(JwtClaims.UserId)),
            principal.FindFirstValue(JwtClaims.Name) ?? "",
            principal.FindAll(JwtClaims.Role).Select(c => c.Value).ToHashSet(),
            ParseGuid(principal.FindFirstValue(JwtClaims.TenantId)));
    }

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var guid) ? guid : null;
}
