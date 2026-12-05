using System.Text.Json;

namespace Plates.Engine;

/// <summary>A progression scheme, selected by <see cref="Key"/>. Parameters and state stay JSON so a new scheme needs no migration.</summary>
public interface IProgressionScheme
{
    string Key { get; }

    int PlannedSets(JsonElement parameters);

    /// <summary>
    /// Checks a coach's parameter JSON for program creation. Valid: <paramref name="parameters"/> is the JSON to store,
    /// defaults filled in. Invalid: <paramref name="errors"/> lists every problem in Lithuanian.
    /// </summary>
    bool TryCreateParameters(JsonElement input, out JsonElement parameters, out IReadOnlyList<string> errors);

    /// <summary>
    /// The first Target and the fresh scheme state for an exercise when a program is assigned (no failures). The Target
    /// is not rounded: it is what the coach entered.
    /// </summary>
    ExerciseStart Start(JsonElement parameters);

    ProgressionOutcome Progress(JsonElement parameters, ExerciseState state, ExerciseLog log);
}
