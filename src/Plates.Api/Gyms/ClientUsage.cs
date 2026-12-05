using Plates.Api.Accounts;
using Plates.Api.Data;

namespace Plates.Api.Gyms;

/// <summary>
/// The clients that count toward a Gym's Plan limit (spec, account decision 2): all its client users plus its pending,
/// unexpired client Invitations. Expired, revoked and accepted Invitations and coach Invitations do not count.
/// </summary>
public sealed record ClientUsage(int ClientUsers, int PendingClientInvitations)
{
    public int Total => ClientUsers + PendingClientInvitations;
}

public sealed record GymWithClientUsage(Gym Gym, ClientUsage ClientUsage);

public static class ClientUsageQueries
{
    /// <summary>
    /// Each Gym with its <see cref="ClientUsage"/>, in one SQL statement: the one place for the count, used by the client
    /// limit check, <c>GET /gym</c> and the administrator's gym list. <paramref name="users"/> and
    /// <paramref name="invitations"/> are where it reads from: the gym-filtered sets in a Gym's own requests, the
    /// filter-bypassed sets for the administrator. Either way it counts per Gym by <c>TenantId</c>.
    /// </summary>
    public static IQueryable<GymWithClientUsage> WithClientUsage(
        this IQueryable<Gym> gyms, PlatesDbContext db, IQueryable<User> users, IQueryable<Invitation> invitations, DateTimeOffset now)
    {
        var clientUsers = users.Where(u =>
            db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Client)));
        var pendingClientInvitations = invitations.Where(Invitation.PendingAt(now)).Where(i => i.Roles.Contains(Roles.Client));

        return gyms.Select(g => new GymWithClientUsage(
            g,
            new ClientUsage(
                clientUsers.Count(u => u.TenantId == g.Id),
                pendingClientInvitations.Count(i => i.TenantId == g.Id))));
    }
}
