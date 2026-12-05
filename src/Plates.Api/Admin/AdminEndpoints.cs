using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Gyms;
using Plates.Api.Invitations;

namespace Plates.Api.Admin;

/// <summary>The platform administrator's endpoints: Gyms and their Plans.</summary>
public static class AdminEndpoints
{
    public const string NameRequired = "Įveskite sporto salės pavadinimą";
    public const string GymNotFound = "Sporto salė nerasta";
    public const string PlanRequired = "Pasirinkite planą";
    public static readonly string NameTooLong = $"Sporto salės pavadinimas negali būti ilgesnis nei {Gym.MaxNameLength} simbolių";

    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/admin").WithTags("Admin").RequirePermission(Permission.ManageGyms);
        admin.MapGet("/gyms", ListGyms);
        admin.MapPost("/gyms", CreateGym);
        admin.MapPut("/gyms/{id:guid}/plan", ChangePlan);
    }

    /// <summary>Every Gym with its Plan and its client count (<see cref="ClientUsage.Total"/>), ordered by name.</summary>
    private static async Task<Ok<AdminGymResponse[]>> ListGyms(PlatesDbContext db, TimeProvider timeProvider)
    {
        var gyms = await WithClientUsageAcrossGyms(db, db.Gyms.OrderBy(g => g.Name), timeProvider.GetUtcNow()).ToListAsync();
        return TypedResults.Ok(gyms.Select(g => AdminGymResponse.From(g.Gym, g.ClientUsage.Total)).ToArray());
    }

    /// <summary>Sets a Gym's Plan by hand (no payments). Existing clients stay even if the new limit is lower.</summary>
    private static async Task<Results<Ok<AdminGymResponse>, ProblemHttpResult, ValidationProblem>> ChangePlan(
        Guid id, ChangePlanRequest request, PlatesDbContext db, TimeProvider timeProvider)
    {
        // Only the exact names; Enum.TryParse alone would also take "1" or "unlimited".
        if (request.Plan is null || !Enum.GetNames<Plan>().Contains(request.Plan))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["plan"] = [PlanRequired] });
        }

        var gym = await db.Gyms.SingleOrDefaultAsync(g => g.Id == id);
        if (gym is null)
        {
            return TypedResults.Problem(detail: GymNotFound, statusCode: StatusCodes.Status404NotFound);
        }

        gym.Plan = Enum.Parse<Plan>(request.Plan);
        await db.SaveChangesAsync();

        var updated = await WithClientUsageAcrossGyms(db, db.Gyms.Where(g => g.Id == id), timeProvider.GetUtcNow()).SingleAsync();
        return TypedResults.Ok(AdminGymResponse.From(updated.Gym, updated.ClientUsage.Total));
    }

    /// <summary>Each Gym with its <see cref="ClientUsage"/>, the same count as <c>GET /gym</c> and the client limit check.</summary>
    private static IQueryable<GymWithClientUsage> WithClientUsageAcrossGyms(PlatesDbContext db, IQueryable<Gym> gyms, DateTimeOffset now) =>
        gyms.WithClientUsage(
            db,
            // Gym filter bypass (spec, account decision 6): the administrator has no Gym, so the filter would hide
            // every user and Invitation; both are counted per Gym by TenantId instead.
            db.Users.IgnoreQueryFilters(),
            db.Invitations.IgnoreQueryFilters(),
            now);

    /// <summary>Creates a Gym on the 5-client Plan together with its owner Invitation, in one save.</summary>
    private static async Task<Results<Created<CreateGymResponse>, ValidationProblem>> CreateGym(
        CreateGymRequest request, PlatesDbContext db, InvitationIssuer invitationIssuer)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = [NameRequired] });
        }

        if (name.Length > Gym.MaxNameLength)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = [NameTooLong] });
        }

        var gym = new Gym { Id = Guid.NewGuid(), Name = name };
        db.Gyms.Add(gym);

        // Written straight into the new Gym by its ID: inserts never pass through the gym filter.
        string[] roles = request.AlsoCoach ? [Roles.Coach, Roles.Owner] : [Roles.Owner];
        var (invitation, link) = invitationIssuer.Issue(gym.Id, roles, invitedById: null);
        db.Invitations.Add(invitation);

        await db.SaveChangesAsync();
        // No Location header: there is no single-Gym endpoint to point to.
        return TypedResults.Created((string?)null, new CreateGymResponse(AdminGymResponse.From(gym, clientCount: 0), link));
    }
}

public sealed record CreateGymRequest(string? Name, bool AlsoCoach);

/// <summary><see cref="Plan"/> is taken as a string so an unknown plan name gets the Lithuanian error, not a binding error.</summary>
public sealed record ChangePlanRequest(string? Plan);

public sealed record AdminGymResponse(Guid Id, string Name, Plan Plan, int? ClientLimit, int ClientCount)
{
    public static AdminGymResponse From(Gym gym, int clientCount) =>
        new(gym.Id, gym.Name, gym.Plan, gym.Plan.ClientLimit(), clientCount);
}

public sealed record CreateGymResponse(AdminGymResponse Gym, InvitationLinkResponse OwnerInvitation);
