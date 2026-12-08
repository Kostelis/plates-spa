using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Engine;

namespace Plates.Api.Programs;

/// <summary>A coach assigns an own program to an own client; the client sees the current Target and Record of each exercise.</summary>
public static class AssignmentEndpoints
{
    public const string ProgramRequired = "Pasirinkite programą";
    public const string ClientNotFound = "Klientas nerastas";
    public const string ProgramNotFound = "Programa nerasta";
    public const string ProgramChanged = "Kliento programa ką tik pakeista. Bandykite dar kartą.";

    public static void MapAssignmentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut("/clients/{clientId:guid}/program", Assign)
            .WithTags("Programs")
            .RequirePermission(Permission.AssignPrograms)
            .ProducesProblem(StatusCodes.Status409Conflict);
        app.MapGet("/me/targets", Targets).WithTags("Programs").RequirePermission(Permission.ViewOwnTargets);
    }

    /// <summary>
    /// Makes the program the client's one active program. Every exercise of it starts again: Target = starting weight,
    /// fresh scheme state; an existing Record stays. Rows of exercises not in the program are left as they are. A foreign
    /// client or program (another Gym, another coach) gets exactly the response of a missing one; the client is checked first.
    /// When a concurrent assignment or workout wrote the same states first, nothing is saved and the answer is 409.
    /// </summary>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Assign(
        Guid clientId, AssignProgramRequest request, GymContext gymContext, PlatesDbContext db, ProgressionEngine engine)
    {
        // Only gym users hold AssignPrograms, and every gym user has a Gym and a user ID.
        var tenantId = gymContext.TenantId ?? throw new InvalidOperationException("A caller without a Gym passed the permission check.");
        var coachId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check.");

        if (request.ProgramId is not { } programId)
        {
            return TypedResults.Problem(detail: ProgramRequired, statusCode: StatusCodes.Status400BadRequest);
        }

        // Only clients have a coach, and the gym filter hides other Gyms' users.
        var client = await db.Users.SingleOrDefaultAsync(u => u.Id == clientId && u.CoachId == coachId);
        if (client is null)
        {
            return TypedResults.Problem(detail: ClientNotFound, statusCode: StatusCodes.Status404NotFound);
        }

        var program = await db.Programs
            .Include(p => p.Exercises)
            .SingleOrDefaultAsync(p => p.Id == programId && p.CoachId == coachId);
        if (program is null)
        {
            return TypedResults.Problem(detail: ProgramNotFound, statusCode: StatusCodes.Status404NotFound);
        }

        await StartExercisesAsync(db, engine, tenantId, [clientId], program.Exercises);
        client.ActiveProgramId = program.Id;

        // One SaveChanges is one transaction: the active program and every state change together or not at all.
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception e) when (e is DbUpdateConcurrencyException
                                      or DbUpdateException
                                      {
                                          InnerException: PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: ClientExerciseState.ClientExerciseIndex,
                                          },
                                      })
        {
            // A concurrent assignment or workout wrote one of these states first: it inserted a row this request also
            // inserts (the unique index), or changed a row this request updates (the xmin token). Nothing was saved.
            return TypedResults.Problem(detail: ProgramChanged, statusCode: StatusCodes.Status409Conflict);
        }

        return TypedResults.NoContent();
    }

    /// <summary>
    /// The caller's (the client's) exercises of the active program in program order, each with its Target and Record;
    /// empty when no program is assigned.
    /// </summary>
    private static async Task<Ok<TargetResponse[]>> Targets(GymContext gymContext, PlatesDbContext db, ProgressionEngine engine)
    {
        var activeProgramId = await db.Users
            .Where(u => u.Id == gymContext.UserId)
            .Select(u => u.ActiveProgramId)
            .SingleOrDefaultAsync();
        if (activeProgramId is null)
        {
            return TypedResults.Ok(Array.Empty<TargetResponse>());
        }

        var exercises = await db.ProgramExercises
            .Where(e => e.ProgramId == activeProgramId)
            .OrderBy(e => e.Position)
            .AsNoTracking()
            .ToListAsync();
        var exerciseIds = exercises.Select(e => e.ExerciseId).ToList();
        var states = await db.ExerciseStates
            .Where(s => s.ClientId == gymContext.UserId && exerciseIds.Contains(s.ExerciseId))
            .AsNoTracking()
            .ToDictionaryAsync(s => s.ExerciseId);
        var catalogue = await ProgramEndpoints.CatalogueNamesAsync(db);

        // Assignment creates a state for every exercise of the program, so each one has a state here.
        return TypedResults.Ok(exercises
            .Select(exercise =>
            {
                var engineExercise = ToEngine(exercise);
                var state = states[exercise.ExerciseId];
                return new TargetResponse(
                    exercise.ExerciseId,
                    catalogue[exercise.ExerciseId],
                    exercise.SchemeKey,
                    engine.PlannedSets(engineExercise),
                    engineExercise.Parameters,
                    state.Target,
                    state.Record);
            })
            .ToArray());
    }

    /// <summary>
    /// Starts every given exercise again for every given client, as assignment does: Target = starting weight, fresh
    /// scheme state; an existing Record stays. A missing state row is added. Only changes the tracked entities; the
    /// caller saves them. Program editing uses it for added exercises.
    /// </summary>
    internal static async Task StartExercisesAsync(
        PlatesDbContext db, ProgressionEngine engine, Guid tenantId,
        IReadOnlyCollection<Guid> clientIds, IReadOnlyCollection<TrainingProgramExercise> exercises)
    {
        if (clientIds.Count == 0 || exercises.Count == 0)
        {
            return;
        }

        var exerciseIds = exercises.Select(e => e.ExerciseId).ToList();
        var states = await db.ExerciseStates
            .Where(s => clientIds.Contains(s.ClientId) && exerciseIds.Contains(s.ExerciseId))
            .ToDictionaryAsync(s => (s.ClientId, s.ExerciseId));

        foreach (var exercise in exercises)
        {
            var start = engine.Start(ToEngine(exercise));
            foreach (var clientId in clientIds)
            {
                if (!states.TryGetValue((clientId, exercise.ExerciseId), out var state))
                {
                    state = new ClientExerciseState
                    {
                        TenantId = tenantId,
                        ClientId = clientId,
                        ExerciseId = exercise.ExerciseId,
                        SchemeState = "",
                    };
                    db.ExerciseStates.Add(state);
                }

                state.Target = start.Target.Kg;
                state.SchemeState = start.SchemeState.GetRawText();
            }
        }
    }

    /// <summary>A stored program exercise as the engine's input; the workout endpoint uses it too.</summary>
    internal static ProgramExercise ToEngine(TrainingProgramExercise exercise) =>
        new(exercise.ExerciseId, exercise.SchemeKey, ProgramResponse.ParseParameters(exercise.Parameters));
}

/// <summary>No Gym or coach field: both come only from the caller's JWT. A missing or null program ID is a 400.</summary>
public sealed record AssignProgramRequest(Guid? ProgramId);

/// <summary>
/// <see cref="Sets"/> is the scheme's planned set count; <see cref="Parameters"/> the scheme's JSON as stored. Weights are
/// kg numbers; <see cref="Record"/> is null until a set qualifies.
/// </summary>
public sealed record TargetResponse(
    Guid ExerciseId, string ExerciseName, string SchemeKey, int Sets, JsonElement Parameters, decimal Target, decimal? Record);
