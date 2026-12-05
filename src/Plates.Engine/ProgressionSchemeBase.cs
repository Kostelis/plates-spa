using System.Text.Json;

namespace Plates.Engine;

/// <summary>
/// The shared pipeline of every scheme: deserialize → <see cref="Decide"/> → rounding (rule 6) → records (rule 7) → serialize state.
/// A new scheme defines its parameter and state types and overrides <see cref="Decide"/>, <see cref="CountPlannedSets"/>,
/// <see cref="StartingTarget"/> and <see cref="FailureCount"/>.
/// </summary>
public abstract class ProgressionSchemeBase<TParameters, TState>(RecordCalculator? records) : IProgressionScheme
    where TState : new()
{
    /// <summary>The one error for parameter JSON that does not fit the scheme's parameters at all.</summary>
    protected const string MalformedParameters = "Netinkami schemos parametrai";

    private readonly RecordCalculator _records = records ?? new RecordCalculator();

    public abstract string Key { get; }

    public int PlannedSets(JsonElement parameters) => CountPlannedSets(Read<TParameters>(parameters));

    public bool TryCreateParameters(JsonElement input, out JsonElement parameters, out IReadOnlyList<string> errors)
    {
        errors = CheckParameters(input, out var checkedParameters);
        if (errors.Count > 0)
        {
            parameters = default;
            return false;
        }

        // Written with the options Read uses, so the stored JSON is what Progress and PlannedSets read back.
        parameters = JsonSerializer.SerializeToElement(
            checkedParameters ?? throw new InvalidOperationException($"{GetType().Name} reported no errors but returned no parameters."),
            JsonSerializerOptions.Web);
        return true;
    }

    public ExerciseStart Start(JsonElement parameters) =>
        new(StartingTarget(Read<TParameters>(parameters)), JsonSerializer.SerializeToElement(new TState(), JsonSerializerOptions.Web));

    public ProgressionOutcome Progress(JsonElement parameters, ExerciseState state, ExerciseLog log)
    {
        var schemeState = state.SchemeState is { } json ? Read<TState>(json) : new TState();
        var decision = Decide(Read<TParameters>(parameters), schemeState, log);

        return new ProgressionOutcome(
            TargetRounding.RoundDown(decision.Target),
            decision.Code,
            DecisionTexts.For(decision.Code),
            FailureCount(decision.State),
            _records.Next(state.Record, log.Sets),
            JsonSerializer.SerializeToElement(decision.State, JsonSerializerOptions.Web));
    }

    /// <summary>
    /// Checks a coach's parameter JSON and returns every problem in Lithuanian, in parameter order. With no errors,
    /// <paramref name="parameters"/> holds the typed parameters, defaults filled in.
    /// </summary>
    protected abstract IReadOnlyList<string> CheckParameters(JsonElement input, out TParameters? parameters);

    protected abstract int CountPlannedSets(TParameters parameters);

    /// <summary>The Target a client starts the exercise with on assignment, as the coach entered it (not rounded).</summary>
    protected abstract Weight StartingTarget(TParameters parameters);

    /// <summary>The Failure counter the outcome reports; the state is its only owner.</summary>
    protected abstract int FailureCount(TState state);

    /// <summary>Decides the next Target before rounding. Caps such as the 500 kg limit belong here.</summary>
    protected abstract SchemeDecision<TState> Decide(TParameters parameters, TState state, ExerciseLog log);

    private static T Read<T>(JsonElement json) =>
        json.Deserialize<T>(JsonSerializerOptions.Web) ?? throw new JsonException($"Expected {typeof(T).Name}, got null.");
}
