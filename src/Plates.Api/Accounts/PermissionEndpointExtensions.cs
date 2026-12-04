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
            .RequireAssertion(context => RolePermissions
                .For(context.User.FindAll(JwtClaims.Role).Select(claim => claim.Value))
                .Grants(required)));
}
