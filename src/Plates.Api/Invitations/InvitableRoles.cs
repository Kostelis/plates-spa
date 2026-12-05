using Plates.Api.Accounts;

namespace Plates.Api.Invitations;

/// <summary>
/// The roles a gym user may put on an Invitation and the <see cref="Permission"/> the inviter needs for each: the one
/// place for this rule. A role missing here cannot be invited through <c>POST /invitations</c> (the owner Invitation
/// comes only from the administrator's <c>POST /admin/gyms</c>).
/// </summary>
public static class InvitableRoles
{
    private static readonly Dictionary<string, Permission> RequiredByRole = new()
    {
        [Roles.Coach] = Permission.InviteCoaches,
        [Roles.Client] = Permission.InviteClients,
    };

    /// <summary>Any one of these flags lets a caller reach <c>POST /invitations</c>: the flags of every invitable role.</summary>
    public static readonly Permission AnyInvitePermission =
        RequiredByRole.Values.Aggregate(Permission.None, (any, required) => any | required);

    /// <summary>The flag the inviter needs to invite <paramref name="role"/> (exact name); null when the role cannot be invited.</summary>
    public static Permission? RequiredPermission(string? role) =>
        role is not null && RequiredByRole.TryGetValue(role, out var required) ? required : null;
}
