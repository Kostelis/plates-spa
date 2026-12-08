namespace Plates.Api.Data;

/// <summary>
/// One exercise of a program: which scheme decides it and that scheme's parameters as <c>jsonb</c> (clarified rule 7),
/// so a new scheme needs no migration. Gym-owned itself, so a direct query is gym-filtered too.
/// </summary>
/// <remarks>Not named <c>ProgramExercise</c>, which is the engine's input type built from it.</remarks>
public class TrainingProgramExercise : IGymOwned
{
    public const int MaxSchemeKeyLength = 50;

    /// <summary>The unique (program, position) index; a unique violation on it is caught by name.</summary>
    public const string ProgramPositionIndex = "IX_ProgramExercises_ProgramId_Position";

    /// <summary>The unique (program, exercise) index; a unique violation on it is caught by name.</summary>
    public const string ProgramExerciseIndex = "IX_ProgramExercises_ProgramId_ExerciseId";

    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    public Guid ProgramId { get; set; }

    /// <summary>0-based position in the program, as the coach sent it.</summary>
    public int Position { get; set; }

    public Guid ExerciseId { get; set; }

    public required string SchemeKey { get; set; }

    /// <summary>The scheme's normalized parameter JSON, as the engine returned it (defaults filled in).</summary>
    public required string Parameters { get; set; }
}
