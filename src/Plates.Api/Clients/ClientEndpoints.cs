using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Programs;
using Plates.Api.Workouts;

namespace Plates.Api.Clients;

/// <summary>A coach sees their own clients with the Stuck count, and a client's decisions with codes and reasons.</summary>
public static class ClientEndpoints
{
    public static void MapClientEndpoints(this IEndpointRouteBuilder app)
    {
        var clients = app.MapGroup("/clients").WithTags("Clients").RequirePermission(Permission.ViewClientProgress);
        clients.MapGet("", List);
        clients.MapGet("/{clientId:guid}/decisions", Decisions).ProducesProblem(StatusCodes.Status404NotFound);
    }

    /// <summary>The caller's (the coach's) clients, each with the active program or none and the Stuck count.</summary>
    private static async Task<Ok<ClientSummaryResponse[]>> List(GymContext gymContext, PlatesDbContext db)
    {
        // Only gym users hold ViewClientProgress, and every gym user has a user ID.
        var coachId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check.");

        return TypedResults.Ok(await ClientSummaries.Query(db, coachId).ToArrayAsync());
    }

    /// <summary>
    /// Every saved workout of the caller's client, of any program, newest first: by Date, then by SubmittedAt; inside a
    /// workout in the order it was logged. A foreign client (another coach's, another Gym's) gets exactly the response of
    /// a missing one. No paging (author's decision, 2026-12-06).
    /// </summary>
    private static async Task<Results<Ok<WorkoutResponse[]>, ProblemHttpResult>> Decisions(
        Guid clientId, GymContext gymContext, PlatesDbContext db)
    {
        var coachId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check.");

        // Only clients have a coach, and the gym filter hides other Gyms' users.
        if (!await db.Users.AnyAsync(u => u.Id == clientId && u.CoachId == coachId))
        {
            return TypedResults.Problem(detail: AssignmentEndpoints.ClientNotFound, statusCode: StatusCodes.Status404NotFound);
        }

        var workouts = await db.Workouts
            .Where(w => w.ClientId == clientId)
            .OrderByDescending(w => w.Date)
            .ThenByDescending(w => w.SubmittedAt)
            .Include(w => w.Exercises)
            .AsNoTracking()
            .ToListAsync();
        var names = await ProgramEndpoints.CatalogueNamesAsync(db);

        return TypedResults.Ok(workouts.Select(workout => WorkoutResponse.From(workout, names)).ToArray());
    }
}
