namespace Plates.Api.Data;

/// <summary>
/// A client's state for one exercise: the current Target, the Record and the scheme's own state as <c>jsonb</c> (the
/// Failure counter under double progression; clarified rule 7). Per client and exercise, not per program, so it survives
/// a program change and the Record carries over (spec, account decision 4).
/// </summary>
/// <remarks>Not named <c>ExerciseState</c>, which is the engine's input type built from it.</remarks>
public class ClientExerciseState : IGymOwned
{
    /// <summary>The unique (client, exercise) index; a unique violation on it is caught by name.</summary>
    public const string ClientExerciseIndex = "IX_ExerciseStates_ClientId_ExerciseId";

    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    public Guid ClientId { get; set; }

    public Guid ExerciseId { get; set; }

    /// <summary>The weight of the next workout, in kg.</summary>
    public decimal Target { get; set; }

    /// <summary>The best estimated one-rep max in kg; null until a set qualifies (rule 7).</summary>
    public decimal? Record { get; set; }

    /// <summary>The scheme's state JSON, as the engine wrote it.</summary>
    public required string SchemeState { get; set; }

    /// <summary>
    /// The concurrency token: PostgreSQL's system column <c>xmin</c>, changed by every write of the row (no real column).
    /// An update whose row changed since it was read updates nothing, so two writers cannot both progress one state.
    /// </summary>
    public uint Version { get; set; }
}
