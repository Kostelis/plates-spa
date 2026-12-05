namespace Plates.Api.Data;

/// <summary>One logged set of a workout exercise, as the client sent it.</summary>
public class WorkoutSet : IGymOwned
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    public Guid WorkoutExerciseId { get; set; }

    /// <summary>1-based, the set number the validation errors use.</summary>
    public int Number { get; set; }

    /// <summary>The weight lifted, in kg.</summary>
    public decimal Weight { get; set; }

    public int Reps { get; set; }
}
