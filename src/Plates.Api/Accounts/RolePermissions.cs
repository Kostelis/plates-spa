namespace Plates.Api.Accounts;

/// <summary>The role → <see cref="Permission"/> map and the permission check.</summary>
public static class RolePermissions
{
    private static readonly Dictionary<string, Permission> ByRole = new()
    {
        [Roles.PlatformAdmin] = Permission.ManageGyms,
        [Roles.Owner] = Permission.InviteCoaches | Permission.InviteClients | Permission.ViewPlanUsage | Permission.ViewCatalogue,
        [Roles.Coach] = Permission.InviteClients | Permission.ManagePrograms | Permission.ViewCatalogue | Permission.AssignPrograms
            | Permission.ViewClientProgress,
        [Roles.Client] = Permission.ViewCatalogue | Permission.ViewOwnTargets | Permission.LogWorkouts,
    };

    /// <summary>The flags of all the given roles combined; an unknown role grants nothing.</summary>
    public static Permission For(IEnumerable<string> roles)
    {
        var granted = Permission.None;
        foreach (var role in roles)
        {
            granted |= ByRole.GetValueOrDefault(role);
        }

        return granted;
    }

    /// <summary>True when every required flag is granted.</summary>
    public static bool Grants(this Permission granted, Permission required) => (granted & required) == required;
}
