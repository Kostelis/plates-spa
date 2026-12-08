using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;

namespace Plates.Api.Gyms;

/// <summary>The owner's view of their own Gym (from the JWT only).</summary>
public static class GymEndpoints
{
    public static void MapGymEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/gym", GetGym).WithTags("Gym").RequirePermission(Permission.ViewPlanUsage);

        // The owner's client invitation form is the only use, so it shares that form's gate (author's decision 2026-12-08).
        app.MapGet("/coaches", GetCoaches).WithTags("Gym").RequirePermission(Permission.InviteCoaches);
    }

    /// <summary>The caller's Gym with its Plan and client usage; the count goes through the gym filter only.</summary>
    private static async Task<Ok<GymUsageResponse>> GetGym(GymContext gymContext, PlatesDbContext db, TimeProvider timeProvider)
    {
        // Only gym users hold ViewPlanUsage, and every gym user has a Gym.
        var tenantId = gymContext.TenantId ?? throw new InvalidOperationException("A caller without a Gym passed the permission check.");

        var gym = await db.Gyms.Where(g => g.Id == tenantId)
            .WithClientUsage(db, db.Users, db.Invitations, timeProvider.GetUtcNow())
            .SingleAsync();

        return TypedResults.Ok(GymUsageResponse.From(gym));
    }

    /// <summary>The caller's Gym's coaches, an owner who is also a coach included, in Lithuanian name order.</summary>
    private static async Task<Ok<CoachResponse[]>> GetCoaches(PlatesDbContext db)
    {
        var coaches = await GymCoaches.Of(db).Select(c => new CoachResponse(c.Id, c.DisplayName)).ToListAsync();

        return TypedResults.Ok(coaches.OrderBy(c => c.DisplayName, LithuanianOrder.Names).ThenBy(c => c.Id).ToArray());
    }
}

/// <summary><see cref="ClientLimit"/> is null for the unlimited Plan; <see cref="ClientCount"/> is what the limit is checked against.</summary>
public sealed record GymUsageResponse(
    Guid Id, string Name, Plan Plan, int? ClientLimit, int ClientUsers, int PendingClientInvitations, int ClientCount)
{
    public static GymUsageResponse From(GymWithClientUsage gym) => new(
        gym.Gym.Id,
        gym.Gym.Name,
        gym.Gym.Plan,
        gym.Gym.Plan.ClientLimit(),
        gym.ClientUsage.ClientUsers,
        gym.ClientUsage.PendingClientInvitations,
        gym.ClientUsage.Total);
}
