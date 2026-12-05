namespace Plates.Api.Data;

/// <summary>A coach's program: an ordered list of Catalogue exercises, each with its Progression scheme and parameters.</summary>
/// <remarks>Not named <c>Program</c>, which is the API's entry-point class.</remarks>
public class TrainingProgram : IGymOwned
{
    public const int MaxNameLength = 200;

    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>The coach who created the program; only they see and assign it (author's decision C, 2026-12-05).</summary>
    public Guid CoachId { get; set; }

    public required string Name { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<TrainingProgramExercise> Exercises { get; set; } = [];
}
