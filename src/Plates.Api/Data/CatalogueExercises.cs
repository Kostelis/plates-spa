namespace Plates.Api.Data;

/// <summary>
/// The Catalogue exercises with their fixed IDs, seeded by migrations in every environment. Later slices, the demo data
/// and the tests reference them by these IDs. A change here needs a new migration.
/// </summary>
public static class CatalogueExercises
{
    public static readonly Guid Squat = Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a01");
    public static readonly Guid BenchPress = Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a02");
    public static readonly Guid Deadlift = Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a03");
    public static readonly Guid OverheadPress = Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a04");
    public static readonly Guid BarbellRow = Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a05");
    public static readonly Guid FrontSquat = Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a06");

    internal static readonly Exercise[] Seed =
    [
        new() { Id = Squat, Name = "Pritūpimas" },
        new() { Id = BenchPress, Name = "Spaudimas gulint" },
        new() { Id = Deadlift, Name = "Mirties trauka" },
        new() { Id = OverheadPress, Name = "Spaudimas stovint" },
        new() { Id = BarbellRow, Name = "Štangos trauka pasilenkus" },
        new() { Id = FrontSquat, Name = "Priekinis pritūpimas" },
    ];
}
