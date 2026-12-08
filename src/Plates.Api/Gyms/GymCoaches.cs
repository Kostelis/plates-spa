using Plates.Api.Accounts;
using Plates.Api.Data;

namespace Plates.Api.Gyms;

/// <summary>The one definition of "a coach of the caller's Gym", used by the client Invitation check and <c>GET /coaches</c>.</summary>
public static class GymCoaches
{
    /// <summary>Users with the coach role, through the gym filter only: another Gym's coaches are never found.</summary>
    public static IQueryable<User> Of(PlatesDbContext db) =>
        db.Users.Where(u =>
            db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Coach)));
}
