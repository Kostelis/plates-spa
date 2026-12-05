using System.Security.Claims;

namespace Plates.Api.Accounts;

public static class PermissionEndpointExtensions
{
    /// <summary>
    /// Lets through only signed-in users whose roles grant every flag in <paramref name="required"/>:
    /// no token → 401, a missing flag → 403. Works on a single endpoint or a whole group.
    /// </summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, Permission required)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => GrantedTo(context.User).Grants(required)));

    /// <summary>
    /// Lets through only signed-in users whose roles grant at least one flag in <paramref name="anyOf"/>:
    /// no token → 401, none of the flags → 403. The endpoint then checks which of them the request needs.
    /// </summary>
    public static TBuilder RequireAnyPermission<TBuilder>(this TBuilder builder, Permission anyOf)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => (GrantedTo(context.User) & anyOf) != Permission.None));

    private static Permission GrantedTo(ClaimsPrincipal user) =>
        RolePermissions.For(user.FindAll(JwtClaims.Role).Select(claim => claim.Value));
}
