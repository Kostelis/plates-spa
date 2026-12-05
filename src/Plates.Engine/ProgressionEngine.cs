using System.Collections.ObjectModel;
using System.Text.Json;

namespace Plates.Engine;

/// <summary>Decides the next Target for an exercise with the progression scheme its program names.</summary>
public sealed class ProgressionEngine(IEnumerable<IProgressionScheme> schemes, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private Dictionary<string, IProgressionScheme>? _schemes;

    /// <summary>Validates the workout (rule 1) first; when it is valid, decides every logged exercise. Skipped exercises get no outcome.</summary>
    /// <remarks>The caller passes a state for every program exercise (created on assignment); a program lists each exercise once.</remarks>
    public WorkoutResult Progress(WorkoutInput input, IReadOnlyDictionary<Guid, ExerciseState> states)
    {
        if (!new WorkoutValidator(PlannedSets, _time).TryValidate(input, out var errors))
        {
            return new WorkoutResult(errors, ReadOnlyDictionary<Guid, ProgressionOutcome>.Empty);
        }

        var program = input.Program.ToDictionary(exercise => exercise.ExerciseId);
        var outcomes = input.Exercises.ToDictionary(
            log => log.ExerciseId,
            log => Progress(program[log.ExerciseId], states[log.ExerciseId], log));

        return new WorkoutResult(errors, outcomes);
    }

    /// <summary>Decides one exercise without rule 1; callers outside the engine go through the workout overload.</summary>
    internal ProgressionOutcome Progress(ProgramExercise exercise, ExerciseState state, ExerciseLog log)
    {
        if (log.ExerciseId != exercise.ExerciseId)
        {
            throw new ArgumentException($"The log is for exercise {log.ExerciseId}, not {exercise.ExerciseId}.", nameof(log));
        }

        // A skipped exercise is left out of the workout, so its state stays as it is (clarified rule 9).
        if (log.Sets.Count == 0)
        {
            throw new ArgumentException($"The log for exercise {log.ExerciseId} has no sets.", nameof(log));
        }

        return Scheme(exercise.SchemeKey).Progress(exercise.Parameters, state, log);
    }

    /// <summary>True when a registered scheme has this exact (case-sensitive) key.</summary>
    public bool HasScheme(string schemeKey) => Schemes.ContainsKey(schemeKey);

    /// <summary>
    /// Checks a coach's parameter JSON for program creation with the named scheme; see
    /// <see cref="IProgressionScheme.TryCreateParameters"/>. An unknown key throws: check <see cref="HasScheme"/> first.
    /// </summary>
    public bool TryCreateParameters(string schemeKey, JsonElement input, out JsonElement parameters, out IReadOnlyList<string> errors) =>
        Scheme(schemeKey).TryCreateParameters(input, out parameters, out errors);

    /// <summary>The first Target and fresh scheme state of a program exercise, for assignment; see <see cref="IProgressionScheme.Start"/>.</summary>
    public ExerciseStart Start(ProgramExercise exercise) => Scheme(exercise.SchemeKey).Start(exercise.Parameters);

    public int PlannedSets(ProgramExercise exercise) => Scheme(exercise.SchemeKey).PlannedSets(exercise.Parameters);

    private Dictionary<string, IProgressionScheme> Schemes => _schemes ??= schemes.ToDictionary(scheme => scheme.Key);

    private IProgressionScheme Scheme(string key) =>
        Schemes.TryGetValue(key, out var scheme)
            ? scheme
            : throw new ArgumentException($"Unknown progression scheme '{key}'.", nameof(key));
}
