using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Errors;
using Plates.Engine;

namespace Plates.Api.Programs;

/// <summary>A coach's programs: create one, list the own ones (author's decision C, 2026-12-05).</summary>
public static class ProgramEndpoints
{
    public const string NameRequired = "Programos pavadinimas negali būti tuščias";
    public const string ExercisesRequired = "Programoje turi būti bent vienas pratimas";
    public const string ExerciseNotInCatalogue = "Pratimo nėra kataloge";
    public const string ExerciseRepeated = "Pratimas programoje nurodytas kelis kartus";
    public const string UnknownScheme = "Nežinoma progresijos schema";

    public static readonly string NameTooLong = $"Programos pavadinimas negali būti ilgesnis nei {TrainingProgram.MaxNameLength} simbolių";

    public static void MapProgramEndpoints(this IEndpointRouteBuilder app)
    {
        var programs = app.MapGroup("/programs").WithTags("Programs").RequirePermission(Permission.ManagePrograms);
        programs.MapPost("", Create);
        programs.MapGet("", List);
    }

    /// <summary>
    /// A new program of the caller (the coach) in the caller's Gym, both from the JWT only. Every error is returned at
    /// once: the program's first, then each exercise's in list order. The parameters are checked by their scheme in the
    /// engine and stored as the engine normalized them.
    /// </summary>
    private static async Task<Results<Created<ProgramResponse>, ProblemHttpResult>> Create(
        CreateProgramRequest request, GymContext gymContext, PlatesDbContext db, ProgressionEngine engine, TimeProvider timeProvider)
    {
        var errors = new List<RequestError>();
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0)
        {
            errors.Add(RequestError.OfRequest(NameRequired));
        }
        else if (name.Length > TrainingProgram.MaxNameLength)
        {
            errors.Add(RequestError.OfRequest(NameTooLong));
        }

        var entries = request.Exercises ?? [];
        if (entries.Length == 0)
        {
            errors.Add(RequestError.OfRequest(ExercisesRequired));
        }

        var catalogue = await CatalogueNamesAsync(db);
        var seen = new HashSet<Guid>();
        var exercises = new List<TrainingProgramExercise>();
        for (var index = 0; index < entries.Length; index++)
        {
            var entry = entries[index];
            var exerciseId = entry?.ExerciseId;
            if (exerciseId is not { } id || !catalogue.ContainsKey(id))
            {
                errors.Add(new RequestError(index, exerciseId, ExerciseNotInCatalogue));
            }
            else if (!seen.Add(id))
            {
                errors.Add(new RequestError(index, id, ExerciseRepeated));
            }

            // An unknown scheme has no parameter check to run.
            if (entry?.SchemeKey is not { } schemeKey || !engine.HasScheme(schemeKey))
            {
                errors.Add(new RequestError(index, exerciseId, UnknownScheme));
                continue;
            }

            if (!engine.TryCreateParameters(schemeKey, entry.Parameters, out var parameters, out var parameterErrors))
            {
                errors.AddRange(parameterErrors.Select(message => new RequestError(index, exerciseId, message)));
                continue;
            }

            exercises.Add(new TrainingProgramExercise
            {
                Position = index,
                ExerciseId = entry.ExerciseId,
                SchemeKey = schemeKey,
                Parameters = parameters.GetRawText(),
            });
        }

        if (errors.Count > 0)
        {
            return RequestErrors.Problem(errors);
        }

        // Only gym users hold ManagePrograms, and every gym user has a Gym.
        var tenantId = gymContext.TenantId ?? throw new InvalidOperationException("A caller without a Gym passed the permission check.");
        var program = new TrainingProgram
        {
            TenantId = tenantId,
            CoachId = gymContext.UserId ?? throw new InvalidOperationException("A caller without a user ID passed the permission check."),
            Name = name,
            CreatedAt = timeProvider.GetUtcNow(),
            Exercises = exercises,
        };
        exercises.ForEach(exercise => exercise.TenantId = tenantId);
        db.Programs.Add(program);
        await db.SaveChangesAsync();

        // No Location header: there is no single-program endpoint to point to.
        return TypedResults.Created((string?)null, ProgramResponse.From(program, catalogue));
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
    private static Task<Dictionary<Guid, string>> CatalogueNamesAsync(PlatesDbContext db) =>
        db.Exercises.ToDictionaryAsync(e => e.Id, e => e.Name);
}

/// <summary>No Gym or coach field: both come only from the caller's JWT.</summary>
public sealed record CreateProgramRequest(string? Name, ProgramExerciseRequest?[]? Exercises);

/// <summary>Missing <see cref="Parameters"/> stay an undefined element, which the scheme refuses.</summary>
public sealed record ProgramExerciseRequest(Guid ExerciseId, string? SchemeKey, JsonElement Parameters);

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

    private static JsonElement ParseParameters(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}

/// <summary><see cref="Parameters"/> is the scheme's JSON as stored, defaults filled in.</summary>
public sealed record ProgramExerciseResponse(Guid ExerciseId, string ExerciseName, string SchemeKey, JsonElement Parameters);
