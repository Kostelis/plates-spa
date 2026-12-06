using System.Text.Json;

namespace Plates.Engine.Tests;

/// <summary>Builds engine input for top set with back-off sets tests.</summary>
internal static class TopSetBackOff
{
    /// <summary>Its own exercise, so a workout can hold a double progression exercise beside it.</summary>
    public static readonly Guid ExerciseId = Guid.Parse("5e7a9c1b-2d4f-4a6b-8c0d-9e1f2a3b4c5d");

    /// <summary>An engine with both schemes registered, as the API registers them on the scheme branch.</summary>
    public static ProgressionEngine NewEngine() =>
        new([new DoubleProgressionScheme(), new TopSetBackOffScheme()], new FixedTimeProvider(DoubleProgression.Now));

    /// <summary>The section 4 bench press: 1 × 3–5, then 2 × 85 % for 8–10, starting at 100 kg, Increment 5 kg.</summary>
    public static ProgramExercise Bench() =>
        Exercise(new TopSetBackOffParameters(startingWeight: Weight.FromKg(100m), increment: Weight.FromKg(5m)));

    public static ProgramExercise Exercise(TopSetBackOffParameters parameters) =>
        new(ExerciseId, TopSetBackOffScheme.SchemeKey, JsonSerializer.SerializeToElement(parameters, JsonSerializerOptions.Web));

    public static ExerciseState State(decimal? recordKg, int failureCount = 0) => new(
        recordKg is { } kg ? Weight.FromKg(kg) : null,
        JsonSerializer.SerializeToElement(new TopSetBackOffState { FailureCount = failureCount }, JsonSerializerOptions.Web));

    public static ExerciseLog Log(params LoggedSet[] sets) => ExerciseLog.Of(ExerciseId, sets);

    public static LoggedSet Set(decimal kg, int reps) => new(Weight.FromKg(kg), reps);

    /// <summary>A top set and back-off sets at the given weights, one back-off set per entry of <paramref name="backOffReps"/>.</summary>
    public static ExerciseLog TopAndBackOff(decimal topKg, int topReps, decimal backOffKg, params int[] backOffReps) =>
        Log([Set(topKg, topReps), .. backOffReps.Select(reps => Set(backOffKg, reps))]);

    public static bool TryCreate(string json, out JsonElement parameters, out IReadOnlyList<string> errors) =>
        NewEngine().TryCreateParameters(TopSetBackOffScheme.SchemeKey, JsonDocument.Parse(json).RootElement, out parameters, out errors);
}
