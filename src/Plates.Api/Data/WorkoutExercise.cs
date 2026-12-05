using Plates.Engine;

namespace Plates.Api.Data;

/// <summary>
/// One logged exercise of a workout with the engine's outcome: the next Target, the decision code, the Failure counter
/// and the Record after this workout. The reason is not stored; it follows from the code (<see cref="DecisionTexts"/>).
/// </summary>
public class WorkoutExercise : IGymOwned
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    public Guid WorkoutId { get; set; }

    /// <summary>0-based position in the workout, as the client sent it.</summary>
    public int Position { get; set; }

    public Guid ExerciseId { get; set; }

    /// <summary>The next Target, in kg.</summary>
    public decimal Target { get; set; }

    public DecisionCode Code { get; set; }

    public int FailureCount { get; set; }

    /// <summary>The Record after this workout in kg; null while no set has qualified (rule 7).</summary>
    public decimal? Record { get; set; }

    public List<WorkoutSet> Sets { get; set; } = [];
}
