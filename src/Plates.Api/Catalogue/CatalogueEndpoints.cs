using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;

namespace Plates.Api.Catalogue;

/// <summary>The global Catalogue exercises, the same for every Gym.</summary>
public static class CatalogueEndpoints
{
    public static void MapCatalogueEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/exercises", List).WithTags("Catalogue").RequirePermission(Permission.ViewCatalogue);
    }

    /// <summary>Every Catalogue exercise in Lithuanian alphabetical order; a short, migration-seeded list.</summary>
    private static async Task<Ok<CatalogueExerciseResponse[]>> List(PlatesDbContext db)
    {
        var exercises = await db.Exercises.Select(e => new CatalogueExerciseResponse(e.Id, e.Name)).ToListAsync();

        return TypedResults.Ok(exercises.OrderBy(e => e.Name, LithuanianOrder.Names).ToArray());
    }
}

public sealed record CatalogueExerciseResponse(Guid Id, string Name);
