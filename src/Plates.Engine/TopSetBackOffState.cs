namespace Plates.Engine;

/// <summary>What the top set with back-off sets scheme remembers between workouts.</summary>
public sealed class TopSetBackOffState
{
    public int FailureCount { get; init; }
}
