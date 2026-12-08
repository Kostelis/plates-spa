using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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
    public const string ConcurrentWorkout = "Tuo pačiu metu išsaugota kita treniruotė. Pateikite treniruotę dar kartą.";

    public static void MapWorkoutEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/workouts", Submit)
            .WithTags("Workouts")
            .RequirePermission(Permission.LogWorkouts)
            .Produces<RequestErrorsProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    /// <summary>
    /// Checks in this order and answers at the first failing step, saving nothing: the workout ID; the replay (a workout ID
    /// the caller already saved returns that saved result with 200, whatever the rest of the body); the rest of the request
    /// shape (one <c>detail</c>); an active program; negative weights (only those errors, decision A); then the engine
    /// (rule 1, every error). A valid workout is saved with its outcomes and the updated states in one transaction (201).
    /// Only the caller's active program and own states are read, so an exercise of another program counts as not in the
    /// program.
    /// </summary>
    internal static async Task<Results<Ok<WorkoutResponse>, Created<WorkoutResponse>, ProblemHttpResult>> Submit(
        SubmitWorkoutRequest request, GymContext gymContext, PlatesDbContext db, ProgressionEngine engine, TimeProvider timeProvider)
    {
        // Only clients hold LogWorkouts, and every client has a Gym and a user ID.
        var tenantId = gymContext.TenantId ?? throw new InvalidOperationException("A caller without a Gym passed the permission check.");
        var clientId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check.");

        if (request.WorkoutId is not { } workoutId || workoutId == Guid.Empty)
        {
            return BadRequest(WorkoutIdMissing);
        }

        // A resubmit returns the saved result without running the engine, even if the body or the program changed since.
        if (await FindSavedAsync(db, clientId, workoutId) is { } saved)
        {
            return TypedResults.Ok(WorkoutResponse.From(saved, await ProgramEndpoints.CatalogueNamesAsync(db)));
        }

        if (!TryRead(request, workoutId, out var submitted, out var shapeError))
        {
            return BadRequest(shapeError);
        }

        var activeProgramId = await db.Users
            .Where(u => u.Id == clientId)
            .Select(u => u.ActiveProgramId)
            .SingleOrDefaultAsync();
        if (activeProgramId is null)
        {
            return BadRequest(NoActiveProgram);
        }

        var negativeWeights = submitted.Exercises
            .SelectMany(e => e.Sets.Select((set, index) => (e.ExerciseId, Number: index + 1, set.Kg)))
            .Where(set => set.Kg < 0)
            .Select(set => WorkoutValidator.NegativeWeight(set.ExerciseId, set.Number, set.Kg))
            .ToList();
        if (negativeWeights.Count > 0)
        {
            return RequestErrors.Problem(negativeWeights);
        }

        var programExercises = await db.ProgramExercises
            .Where(e => e.ProgramId == activeProgramId)
            .OrderBy(e => e.Position)
            .AsNoTracking()
            .ToListAsync();
        var exerciseIds = programExercises.Select(e => e.ExerciseId).ToList();
        var states = await db.ExerciseStates
            .Where(s => s.ClientId == clientId && exerciseIds.Contains(s.ExerciseId))
            .ToDictionaryAsync(s => s.ExerciseId);

        var logs = submitted.Exercises
            .Select(e => ExerciseLog.Of(e.ExerciseId, [.. e.Sets.Select(set => new LoggedSet(Weight.FromKg(set.Kg), set.Reps))]))
            .ToList();
        var result = engine.Progress(
            new WorkoutInput([.. programExercises.Select(AssignmentEndpoints.ToEngine)], submitted.Date, logs),
            states.ToDictionary(pair => pair.Key, pair => ToEngineState(pair.Value)));
        if (result.Errors.Count > 0)
        {
            return RequestErrors.Problem(result.Errors);
        }

        var workout = new Workout
        {
            TenantId = tenantId,
            ClientId = clientId,
            ClientWorkoutId = submitted.WorkoutId,
            // The calendar date in the client's own offset, the date the engine checked; not the UTC date.
            Date = DateOnly.FromDateTime(submitted.Date.DateTime),
            SubmittedAt = timeProvider.GetUtcNow(),
            Exercises = [.. submitted.Exercises.Select((exercise, position) =>
                ToWorkoutExercise(tenantId, position, exercise, result.Outcomes[exercise.ExerciseId]))],
        };

        return await SaveAsync(db, workout, result.Outcomes, states);
    }

    /// <summary>
    /// Saves the workout with its outcomes and applies every outcome to its state, together or not at all: 201 when saved;
    /// 200 with the saved result when a concurrent request saved the same workout ID first; 409 when a state changed since it
    /// was read.
    /// </summary>
    private static async Task<Results<Ok<WorkoutResponse>, Created<WorkoutResponse>, ProblemHttpResult>> SaveAsync(
        PlatesDbContext db, Workout workout, IReadOnlyDictionary<Guid, ProgressionOutcome> outcomes,
        Dictionary<Guid, ClientExerciseState> states)
    {
        // The workout row goes first, in its own SaveChanges: a concurrent request with the same workout ID waits on the
        // unique index and fails there before it touches any state, so it always gets the saved result, never the state's
        // 409 (guard order, option 1). Disposed without a commit, the transaction rolls back.
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.Workouts.Add(workout);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: Workout.ClientWorkoutIdIndex,
                                          })
        {
            // The same workout was saved by a concurrent request, which has committed. PostgreSQL has aborted this
            // transaction, so roll back first, then read the winner's workout.
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            var winner = await FindSavedAsync(db, workout.ClientId, workout.ClientWorkoutId)
                ?? throw new InvalidOperationException("The unique workout index was violated, but no saved workout was found.");
            return TypedResults.Ok(WorkoutResponse.From(winner, await ProgramEndpoints.CatalogueNamesAsync(db)));
        }

        // Skipped exercises have no outcome, so their states stay as they are.
        foreach (var (exerciseId, outcome) in outcomes)
        {
            var state = states[exerciseId];
            state.Target = outcome.Target.Kg;
            state.Record = outcome.Record?.Kg;
            state.SchemeState = outcome.SchemeState.GetRawText();
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // A state changed since it was read (its xmin token): another workout or an assignment committed first. The
            // whole workout is rolled back, so its ID stays free for a resubmit against the new state.
            await transaction.RollbackAsync();
            return TypedResults.Problem(detail: ConcurrentWorkout, statusCode: StatusCodes.Status409Conflict);
        }

        await transaction.CommitAsync();

        // No Location header: there is no single-workout endpoint to point to.
        return TypedResults.Created((string?)null, WorkoutResponse.From(workout, await ProgramEndpoints.CatalogueNamesAsync(db)));
    }

    /// <summary>
    /// The caller's saved workout with this client-generated ID, with its outcomes; null when there is none. Filtered by
    /// the caller's user ID and the gym filter, so another client's or Gym's workout with the same ID is never found.
    /// </summary>
    private static Task<Workout?> FindSavedAsync(PlatesDbContext db, Guid clientId, Guid workoutId) =>
        db.Workouts
            .Include(w => w.Exercises.OrderBy(e => e.Position))
            .AsNoTracking()
            .SingleOrDefaultAsync(w => w.ClientId == clientId && w.ClientWorkoutId == workoutId);

    /// <summary>
    /// Checks the rest of the request shape (the workout ID is already checked): the request in a non-null form, or the
    /// text of its first missing value, so a missing weight is never saved as a real 0 kg set. Every exercise ID is checked
    /// before any set; null sets count as no sets.
    /// </summary>
    private static bool TryRead(
        SubmitWorkoutRequest request,
        Guid workoutId,
        [NotNullWhen(true)] out SubmittedWorkout? submitted,
        [NotNullWhen(false)] out string? error)
    {
        submitted = null;
        error = null;

        if (request.Date is not { } date)
        {
            error = DateMissing;
            return false;
        }

        if (request.Exercises is null or [])
        {
            error = NoExercises;
            return false;
        }

        var entries = new List<(Guid ExerciseId, WorkoutSetRequest?[] Sets)>();
        foreach (var entry in request.Exercises)
        {
            if (entry is not { ExerciseId: { } exerciseId } || exerciseId == Guid.Empty)
            {
                error = ExerciseMissing;
                return false;
            }

            entries.Add((exerciseId, entry.Sets ?? []));
        }

        var exercises = new List<SubmittedExercise>();
        foreach (var (exerciseId, sets) in entries)
        {
            var checkedSets = new List<(decimal Kg, int Reps)>();
            foreach (var set in sets)
            {
                if (set is not { Weight: { } kg, Reps: { } reps })
                {
                    error = SetIncomplete;
                    return false;
                }

                checkedSets.Add((kg, reps));
            }

            exercises.Add(new SubmittedExercise(exerciseId, [.. checkedSets]));
        }

        submitted = new SubmittedWorkout(workoutId, date, [.. exercises]);
        return true;
    }

    private static ProblemHttpResult BadRequest(string detail) =>
        TypedResults.Problem(detail: detail, statusCode: StatusCodes.Status400BadRequest);

    /// <summary>The stored state as the engine's input; the scheme state is read from the row as stored.</summary>
    private static ExerciseState ToEngineState(ClientExerciseState state)
    {
        using var schemeState = JsonDocument.Parse(state.SchemeState);
        return new ExerciseState(state.Record is { } record ? Weight.FromKg(record) : null, schemeState.RootElement.Clone());
    }

    /// <summary>One logged exercise with its sets as sent and the engine's outcome, for storage.</summary>
    private static WorkoutExercise ToWorkoutExercise(Guid tenantId, int position, SubmittedExercise exercise, ProgressionOutcome outcome) =>
        new()
        {
            TenantId = tenantId,
            Position = position,
            ExerciseId = exercise.ExerciseId,
            Target = outcome.Target.Kg,
            Code = outcome.Code,
            FailureCount = outcome.FailureCount,
            Record = outcome.Record?.Kg,
            Sets = [.. exercise.Sets.Select((set, index) => new WorkoutSet
            {
                TenantId = tenantId,
                Number = index + 1,
                Weight = set.Kg,
                Reps = set.Reps,
            })],
        };

    /// <summary>A request that passed the shape check: every value present, sets in the order they were done.</summary>
    private sealed record SubmittedWorkout(Guid WorkoutId, DateTimeOffset Date, SubmittedExercise[] Exercises);

    private sealed record SubmittedExercise(Guid ExerciseId, (decimal Kg, int Reps)[] Sets);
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

/// <summary>
/// A saved workout, as <c>POST /workouts</c> returns it and the coach's decisions list shows it. <see cref="WorkoutId"/>
/// is the client's ID; <see cref="Date"/> the workout's calendar date in the client's own offset; <see cref="Exercises"/>
/// the logged exercises in request order.
/// </summary>
public sealed record WorkoutResponse(Guid WorkoutId, DateOnly Date, WorkoutOutcomeResponse[] Exercises)
{
    /// <summary>Built from the saved workout with its exercises; the reason follows from the code.</summary>
    public static WorkoutResponse From(Workout workout, IReadOnlyDictionary<Guid, string> exerciseNames) =>
        new(workout.ClientWorkoutId, workout.Date, [.. workout.Exercises
            .OrderBy(e => e.Position)
            .Select(e => new WorkoutOutcomeResponse(
                e.ExerciseId, exerciseNames[e.ExerciseId], e.Target, e.Code, DecisionTexts.For(e.Code), e.FailureCount, e.Record))]);
}

/// <summary>Weights are kg numbers; <see cref="Code"/> is the English decision name; <see cref="Record"/> is null until a set qualifies.</summary>
public sealed record WorkoutOutcomeResponse(
    Guid ExerciseId, string ExerciseName, decimal Target, DecisionCode Code, string Reason, int FailureCount, decimal? Record);
