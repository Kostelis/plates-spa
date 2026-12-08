using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Errors;
using Plates.Engine;

namespace Plates.Api.Programs;

/// <summary>A coach's programs: create one, edit one, list the own ones (author's decision C, 2026-12-05).</summary>
public static class ProgramEndpoints
{
    public const string NameRequired = "Programos pavadinimas negali būti tuščias";
    public const string ExercisesRequired = "Programoje turi būti bent vienas pratimas";
    public const string ExerciseNotInCatalogue = "Pratimo nėra kataloge";
    public const string ExerciseRepeated = "Pratimas programoje nurodytas kelis kartus";
    public const string UnknownScheme = "Nežinoma progresijos schema";
    public const string ProgramEdited = "Programa ką tik pakeista. Bandykite dar kartą.";

    public static readonly string NameTooLong = $"Programos pavadinimas negali būti ilgesnis nei {TrainingProgram.MaxNameLength} simbolių";

    public static void MapProgramEndpoints(this IEndpointRouteBuilder app)
    {
        var programs = app.MapGroup("/programs").WithTags("Programs").RequirePermission(Permission.ManagePrograms);
        programs.MapPost("", Create)
            .Produces<RequestErrorsProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json");
        programs.MapPut("/{programId:guid}", Update)
            .Produces<RequestErrorsProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        programs.MapGet("", List);
    }

    /// <summary>
    /// A new program of the caller (the coach) in the caller's Gym, both from the JWT only. Every error is returned at
    /// once: the program's first, then each exercise's in list order. The parameters are checked by their scheme in the
    /// engine and stored as the engine normalized them.
    /// </summary>
    internal static async Task<Results<Created<ProgramResponse>, ProblemHttpResult>> Create(
        CreateProgramRequest request, GymContext gymContext, PlatesDbContext db, ProgressionEngine engine, TimeProvider timeProvider)
    {
        // Only gym users hold ManagePrograms, and every gym user has a Gym and a user ID.
        var tenantId = gymContext.TenantId ?? throw new InvalidOperationException("A caller without a Gym passed the permission check.");
        var coachId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check.");

        var catalogue = await CatalogueNamesAsync(db);
        var (name, exercises, errors) = CheckRequest(request, catalogue, engine, tenantId);
        if (errors.Count > 0)
        {
            return RequestErrors.Problem(errors);
        }

        var program = new TrainingProgram
        {
            TenantId = tenantId,
            CoachId = coachId,
            Name = name,
            CreatedAt = timeProvider.GetUtcNow(),
            Exercises = exercises,
        };
        db.Programs.Add(program);
        await db.SaveChangesAsync();

        // No Location header: there is no single-program endpoint to point to.
        return TypedResults.Created((string?)null, ProgramResponse.From(program, catalogue));
    }

    /// <summary>
    /// The caller's (the creator coach's) program takes the body's name and exercises, checked as on creation; the
    /// program is looked up first, so a foreign or missing one is a 404 whatever the body. Kept exercises keep every
    /// client's state; an added exercise, or a kept one whose scheme key changed, starts again for every client whose
    /// active program this is, as on assignment (the Record stays); a removed one leaves the states as they are. The
    /// exercise rows are deleted and inserted again, all in one transaction. The answer is 409, with nothing saved, when
    /// a concurrent edit of the program saved first (its DELETE of the same rows affects 0 rows, or its rows trip a
    /// program-exercise index) or a concurrent assignment or workout wrote one of the started states first (the state
    /// index or token). A concurrent assignment of this program never interleaves with the edit: the program row lock
    /// makes one wait for the other, so the assigned client gets every exercise.
    /// </summary>
    internal static async Task<Results<Ok<ProgramResponse>, ProblemHttpResult>> Update(
        Guid programId, CreateProgramRequest request, GymContext gymContext, PlatesDbContext db, ProgressionEngine engine)
    {
        // Only gym users hold ManagePrograms, and every gym user has a Gym and a user ID.
        var tenantId = gymContext.TenantId ?? throw new InvalidOperationException("A caller without a Gym passed the permission check.");
        var coachId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check.");

        // The gym filter hides other Gyms' programs; the coach check another coach's.
        var program = await db.Programs
            .Include(p => p.Exercises)
            .SingleOrDefaultAsync(p => p.Id == programId && p.CoachId == coachId);
        if (program is null)
        {
            return TypedResults.Problem(detail: AssignmentEndpoints.ProgramNotFound, statusCode: StatusCodes.Status404NotFound);
        }

        var catalogue = await CatalogueNamesAsync(db);
        var (name, exercises, errors) = CheckRequest(request, catalogue, engine, tenantId);
        if (errors.Count > 0)
        {
            return RequestErrors.Problem(errors);
        }

        // A changed scheme key counts as removed and added: the old scheme state JSON does not fit the new scheme.
        var keptSchemes = program.Exercises.ToDictionary(e => e.ExerciseId, e => e.SchemeKey);
        var started = exercises
            .Where(e => !keptSchemes.TryGetValue(e.ExerciseId, out var schemeKey) || schemeKey != e.SchemeKey)
            .ToList();

        // The lock is the transaction's first statement and holds until the commit or the rollback on dispose. FOR KEY
        // SHARE blocks an assignment's FOR UPDATE of this program, so no client joins the program between this read of
        // its clients and the commit, but not another edit, which still fails at the DELETE below (author's decision
        // 2026-12-09).
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Programs" WHERE "Id" = {program.Id} FOR KEY SHARE""");
        var clientIds = await db.Users.Where(u => u.ActiveProgramId == program.Id).Select(u => u.Id).ToListAsync();
        await ExerciseStarts.StartAsync(db, engine, tenantId, clientIds, started);

        // Tracked deletes, not ExecuteDelete: a concurrent edit's DELETE then affects 0 rows and fails the save.
        program.Name = name;
        db.ProgramExercises.RemoveRange(program.Exercises);
        program.Exercises.Clear();
        program.Exercises.AddRange(exercises);

        // One transaction: the program, its exercises and every started state together or not at all.
        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception e) when (e is DbUpdateConcurrencyException
                                      or DbUpdateException
                                      {
                                          InnerException: PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: TrainingProgramExercise.ProgramPositionIndex
                                                  or TrainingProgramExercise.ProgramExerciseIndex
                                                  or ClientExerciseState.ClientExerciseIndex,
                                          },
                                      })
        {
            // A concurrent edit deleted these exercise rows first or inserted its own, or a concurrent assignment or
            // workout wrote one of these states first. Nothing was saved.
            return TypedResults.Problem(detail: ProgramEdited, statusCode: StatusCodes.Status409Conflict);
        }

        return TypedResults.Ok(ProgramResponse.From(program, catalogue));
    }

    /// <summary>
    /// Checks a create or edit body. Every error is returned at once: the program's first, then each exercise's in list
    /// order. With no errors, returns the trimmed name and the program exercises to store.
    /// </summary>
    private static (string Name, List<TrainingProgramExercise> Exercises, List<RequestError> Errors) CheckRequest(
        CreateProgramRequest request, IReadOnlyDictionary<Guid, string> catalogue, ProgressionEngine engine, Guid tenantId)
    {
        var name = request.Name?.Trim() ?? "";
        var entries = request.Exercises ?? [];
        var errors = CheckProgram(name, entries);

        var seen = new HashSet<Guid>();
        var exercises = new List<TrainingProgramExercise>();
        for (var index = 0; index < entries.Length; index++)
        {
            var (exerciseErrors, exercise) = CheckExercise(index, entries[index], catalogue, seen, engine, tenantId);
            errors.AddRange(exerciseErrors);
            if (exercise is not null)
            {
                exercises.Add(exercise);
            }
        }

        return (name, exercises, errors);
    }

    /// <summary>The errors of the whole program: its (trimmed) name and an empty exercise list.</summary>
    private static List<RequestError> CheckProgram(string name, ProgramExerciseRequest?[] entries)
    {
        var errors = new List<RequestError>();
        if (name.Length == 0)
        {
            errors.Add(RequestError.OfRequest(NameRequired));
        }
        else if (name.Length > TrainingProgram.MaxNameLength)
        {
            errors.Add(RequestError.OfRequest(NameTooLong));
        }

        if (entries.Length == 0)
        {
            errors.Add(RequestError.OfRequest(ExercisesRequired));
        }

        return errors;
    }

    /// <summary>
    /// Checks one entry: in the Catalogue and not repeated (<paramref name="seen"/> collects the earlier entries), a
    /// known scheme, then its parameters. With no errors, returns the program exercise to store; an unknown scheme has
    /// no parameter check to run.
    /// </summary>
    private static (IReadOnlyList<RequestError> Errors, TrainingProgramExercise? Exercise) CheckExercise(
        int index, ProgramExerciseRequest? entry, IReadOnlyDictionary<Guid, string> catalogue, HashSet<Guid> seen,
        ProgressionEngine engine, Guid tenantId)
    {
        var errors = new List<RequestError>();
        var exerciseId = entry?.ExerciseId;
        if (exerciseId is not { } id || !catalogue.ContainsKey(id))
        {
            errors.Add(new RequestError(index, exerciseId, ExerciseNotInCatalogue));
        }
        else if (!seen.Add(id))
        {
            errors.Add(new RequestError(index, id, ExerciseRepeated));
        }

        if (entry?.SchemeKey is not { } schemeKey || !engine.HasScheme(schemeKey))
        {
            errors.Add(new RequestError(index, exerciseId, UnknownScheme));
            return (errors, null);
        }

        if (!engine.TryCreateParameters(schemeKey, entry.Parameters, out var parameters, out var parameterErrors))
        {
            errors.AddRange(parameterErrors.Select(message => new RequestError(index, exerciseId, message)));
        }

        if (errors.Count > 0)
        {
            return (errors, null);
        }

        return ([], new TrainingProgramExercise
        {
            TenantId = tenantId,
            Position = index,
            ExerciseId = exerciseId!.Value,
            SchemeKey = schemeKey,
            Parameters = parameters.GetRawText(),
        });
    }

    /// <summary>The caller's own programs, newest first; the gym filter and the coach check limit them.</summary>
    private static async Task<Ok<ProgramResponse[]>> List(GymContext gymContext, PlatesDbContext db)
    {
        var programs = await db.Programs
            .Where(p => p.CoachId == gymContext.UserId)
            .Include(p => p.Exercises)
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .AsNoTracking()
            .ToListAsync();
        var catalogue = await CatalogueNamesAsync(db);

        return TypedResults.Ok(programs.Select(program => ProgramResponse.From(program, catalogue)).ToArray());
    }

    /// <summary>The whole Catalogue (global, a few migration-seeded rows): its IDs and names.</summary>
    internal static Task<Dictionary<Guid, string>> CatalogueNamesAsync(PlatesDbContext db) =>
        db.Exercises.ToDictionaryAsync(e => e.Id, e => e.Name);
}

/// <summary>The body of creating and of editing a program. No Gym or coach field: both come only from the caller's JWT.</summary>
public sealed record CreateProgramRequest(string? Name, ProgramExerciseRequest?[]? Exercises);

/// <summary>
/// A missing or null <see cref="ExerciseId"/> is reported as not in the Catalogue; missing <see cref="Parameters"/> stay an
/// undefined element, which the scheme refuses.
/// </summary>
public sealed record ProgramExerciseRequest(Guid? ExerciseId, string? SchemeKey, JsonElement Parameters);

public sealed record ProgramResponse(Guid Id, string Name, DateTimeOffset CreatedAt, ProgramExerciseResponse[] Exercises)
{
    public static ProgramResponse From(TrainingProgram program, IReadOnlyDictionary<Guid, string> catalogue) => new(
        program.Id,
        program.Name,
        program.CreatedAt,
        program.Exercises
            .OrderBy(e => e.Position)
            .Select(e => new ProgramExerciseResponse(e.ExerciseId, catalogue[e.ExerciseId], e.SchemeKey, ParseParameters(e.Parameters)))
            .ToArray());

    /// <summary>The stored parameter JSON as an element that outlives its document.</summary>
    internal static JsonElement ParseParameters(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}

/// <summary><see cref="Parameters"/> is the scheme's JSON as stored, defaults filled in.</summary>
public sealed record ProgramExerciseResponse(Guid ExerciseId, string ExerciseName, string SchemeKey, JsonElement Parameters);
