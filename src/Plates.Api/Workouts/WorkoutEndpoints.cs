using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Errors;
using Plates.Api.Programs;
using Plates.Engine;

namespace Plates.Api.Workouts;

/// <summary>A client logs a workout against the active program and gets the next Target of every logged exercise (section 3).</summary>
public static class WorkoutEndpoints
{
    public const string WorkoutIdMissing = "Nenurodytas treniruotės identifikatorius";
    public const string DateMissing = "Nenurodyta treniruotės data";
    public const string NoExercises = "Treniruotėje nėra nė vieno pratimo";
    public const string ExerciseMissing = "Nenurodytas pratimas";
    public const string SetIncomplete = "Serijoje nenurodytas svoris arba pakartojimų skaičius";
    public const string NoActiveProgram = "Jums nepriskirta programa";

    public static void MapWorkoutEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/workouts", Submit).WithTags("Workouts").RequirePermission(Permission.LogWorkouts);
    }

    /// <summary>
    /// Checks in this order and answers at the first failing step, saving nothing: the request shape (one <c>detail</c>),
    /// an active program, negative weights (only those errors, decision A), then the engine (rule 1, every error). A valid
    /// workout is saved with its outcomes and the updated states in one transaction. Only the caller's active program and
    /// own states are read, so an exercise of another program counts as not in the program.
    /// </summary>
    private static async Task<Results<Created<WorkoutResponse>, ProblemHttpResult>> Submit(
        SubmitWorkoutRequest request, GymContext gymContext, PlatesDbContext db, ProgressionEngine engine, TimeProvider timeProvider)
    {
        // Only clients hold LogWorkouts, and every client has a Gym and a user ID.
        var tenantId = gymContext.TenantId ?? throw new InvalidOperationException("A caller without a Gym passed the permission check.");
        var clientId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check.");

        if (ShapeError(request) is { } shapeError)
        {
            return BadRequest(shapeError);
        }

        // ShapeError checked every value below.
        var workoutId = request.WorkoutId!.Value;
        var date = request.Date!.Value;
        var entries = request.Exercises!.Select(e => (ExerciseId: e!.ExerciseId!.Value, Sets: e.Sets ?? [])).ToList();

        var activeProgramId = await db.Users
            .Where(u => u.Id == clientId)
            .Select(u => u.ActiveProgramId)
            .SingleOrDefaultAsync();
        if (activeProgramId is null)
        {
            return BadRequest(NoActiveProgram);
        }

        var negativeWeights = entries
            .SelectMany(e => e.Sets.Select((set, index) => (e.ExerciseId, Number: index + 1, Kg: set!.Weight!.Value)))
            .Where(set => set.Kg < 0)
            .Select(set => WorkoutValidator.NegativeWeight(set.ExerciseId, set.Number, set.Kg))
            .ToList();
        if (negativeWeights.Count > 0)
        {
            return RequestErrors.Problem(negativeWeights);
        }

        var program = await db.ProgramExercises
            .Where(e => e.ProgramId == activeProgramId)
            .OrderBy(e => e.Position)
            .AsNoTracking()
            .ToListAsync();
        var exerciseIds = program.Select(e => e.ExerciseId).ToList();
        var states = await db.ExerciseStates
            .Where(s => s.ClientId == clientId && exerciseIds.Contains(s.ExerciseId))
            .ToDictionaryAsync(s => s.ExerciseId);

        var logs = entries
            .Select(e => ExerciseLog.Of(e.ExerciseId, [.. e.Sets.Select(set => new LoggedSet(Weight.FromKg(set!.Weight!.Value), set.Reps!.Value))]))
            .ToList();
        var result = engine.Progress(
            new WorkoutInput([.. program.Select(AssignmentEndpoints.ToEngine)], date, logs),
            states.ToDictionary(pair => pair.Key, pair => ToEngine(pair.Value)));
        if (result.Errors.Count > 0)
        {
            return RequestErrors.Problem(result.Errors);
        }

        var workout = new Workout
        {
            TenantId = tenantId,
            ClientId = clientId,
            ClientWorkoutId = workoutId,
            // The calendar date in the client's own offset, the date the engine checked; not the UTC date.
            Date = DateOnly.FromDateTime(date.DateTime),
            SubmittedAt = timeProvider.GetUtcNow(),
        };
        for (var position = 0; position < entries.Count; position++)
        {
            var (exerciseId, sets) = entries[position];
            var outcome = result.Outcomes[exerciseId];
            workout.Exercises.Add(new WorkoutExercise
            {
                TenantId = tenantId,
                Position = position,
                ExerciseId = exerciseId,
                Target = outcome.Target.Kg,
                Code = outcome.Code,
                FailureCount = outcome.FailureCount,
                Record = outcome.Record?.Kg,
                Sets = [.. sets.Select((set, index) => new WorkoutSet
                {
                    TenantId = tenantId,
                    Number = index + 1,
                    Weight = set!.Weight!.Value,
                    Reps = set.Reps!.Value,
                })],
            });

            var state = states[exerciseId];
            state.Target = outcome.Target.Kg;
            state.Record = outcome.Record?.Kg;
            state.SchemeState = outcome.SchemeState.GetRawText();
        }

        db.Workouts.Add(workout);

        // One SaveChanges is one transaction: the workout, its outcomes and every state change together or not at all.
        await db.SaveChangesAsync();

        // No Location header: there is no single-workout endpoint to point to.
        return TypedResults.Created((string?)null, WorkoutResponse.From(workoutId, workout));
    }

    /// <summary>The first missing value of the request, so a missing weight is never saved as a real 0 kg set; null sets are zero sets.</summary>
    private static string? ShapeError(SubmitWorkoutRequest request)
    {
        if (request.WorkoutId is null || request.WorkoutId == Guid.Empty)
        {
            return WorkoutIdMissing;
        }

        if (request.Date is null)
        {
            return DateMissing;
        }

        if (request.Exercises is null or [])
        {
            return NoExercises;
        }

        if (request.Exercises.Any(e => e?.ExerciseId is null || e.ExerciseId == Guid.Empty))
        {
            return ExerciseMissing;
        }

        if (request.Exercises.Any(e => e!.Sets?.Any(s => s?.Weight is null || s.Reps is null) == true))
        {
            return SetIncomplete;
        }

        return null;
    }

    private static ProblemHttpResult BadRequest(string detail) =>
        TypedResults.Problem(detail: detail, statusCode: StatusCodes.Status400BadRequest);

    /// <summary>The stored state as the engine's input; the scheme state is read from the row as stored.</summary>
    private static ExerciseState ToEngine(ClientExerciseState state)
    {
        using var schemeState = JsonDocument.Parse(state.SchemeState);
        return new ExerciseState(state.Record is { } record ? Weight.FromKg(record) : null, schemeState.RootElement.Clone());
    }
}

/// <summary>
/// No Gym or client field: both come only from the caller's JWT. Every value is nullable so a missing one gets a Lithuanian
/// text instead of a default; <see cref="WorkoutId"/> is generated by the client. Skipped exercises are left out.
/// </summary>
public sealed record SubmitWorkoutRequest(Guid? WorkoutId, DateTimeOffset? Date, WorkoutExerciseRequest?[]? Exercises);

/// <summary>The sets in the order they were done; null counts as no sets.</summary>
public sealed record WorkoutExerciseRequest(Guid? ExerciseId, WorkoutSetRequest?[]? Sets);

/// <summary>The weight in kg, as a plain number so a negative value reaches its own check.</summary>
public sealed record WorkoutSetRequest(decimal? Weight, int? Reps);

/// <summary><see cref="WorkoutId"/> is the client's ID; <see cref="Exercises"/> the logged exercises in request order.</summary>
public sealed record WorkoutResponse(Guid WorkoutId, WorkoutOutcomeResponse[] Exercises)
{
    /// <summary>Built from the saved workout; the reason follows from the code.</summary>
    public static WorkoutResponse From(Guid workoutId, Workout workout) =>
        new(workoutId, [.. workout.Exercises
            .OrderBy(e => e.Position)
            .Select(e => new WorkoutOutcomeResponse(e.ExerciseId, e.Target, e.Code, DecisionTexts.For(e.Code), e.FailureCount, e.Record))]);
}

/// <summary>Weights are kg numbers; <see cref="Code"/> is the English decision name; <see cref="Record"/> is null until a set qualifies.</summary>
public sealed record WorkoutOutcomeResponse(
    Guid ExerciseId, decimal Target, DecisionCode Code, string Reason, int FailureCount, decimal? Record);
