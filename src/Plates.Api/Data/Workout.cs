namespace Plates.Api.Data;

/// <summary>
/// A client's logged workout: its logged sets and the engine's outcome for every logged exercise, so the coach can see the
/// decisions and a resubmit can return the saved result (slice 15). Skipped exercises have no entry.
/// </summary>
public class Workout : IGymOwned
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    public Guid ClientId { get; set; }

    /// <summary>The ID the client generated for this workout (the idempotency key; slice 15 makes it unique per client).</summary>
    public Guid ClientWorkoutId { get; set; }

    /// <summary>The workout's calendar date in the client's own offset, the date the engine checked.</summary>
    public DateOnly Date { get; set; }

    /// <summary>When the API saved the workout (UTC, from the <see cref="TimeProvider"/>).</summary>
    public DateTimeOffset SubmittedAt { get; set; }

    public List<WorkoutExercise> Exercises { get; set; } = [];
}
