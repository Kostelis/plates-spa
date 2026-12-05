namespace Plates.Api.Data;

/// <summary>A Catalogue exercise: global, not gym-owned, seeded by migrations (spec, account decision 5).</summary>
public class Exercise
{
    public const int MaxNameLength = 100;

    public Guid Id { get; set; }

    /// <summary>User-facing, so Lithuanian.</summary>
    public required string Name { get; set; }
}
