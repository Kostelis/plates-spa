using System.Text.Json;
using System.Text.Json.Serialization;
using static System.FormattableString;

namespace Plates.Engine;

/// <summary>
/// Top set with back-off sets (design document section 4): one heavy set, then lighter back-off sets. The weight goes up
/// when the top set reaches its maximum reps; repeated failures lower it by the Deload percentage.
/// </summary>
public sealed class TopSetBackOffScheme(RecordCalculator? records = null)
    : ProgressionSchemeBase<TopSetBackOffParameters, TopSetBackOffState>(records)
{
    public const string SchemeKey = "top-set-back-off";

    private const string TopSet = "Sunkiausios serijos";
    private const string BackOff = "Lengvesnių serijų";

    private const int TopSets = 1;

    /// <summary>
    /// Reads a coach's input strictly: numbers only as JSON numbers, no unknown properties (a typo is not a silently
    /// stored default), property names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions StrictInput = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public override string Key => SchemeKey;

    protected override IReadOnlyList<string> CheckParameters(JsonElement input, out TopSetBackOffParameters? parameters)
    {
        parameters = null;
        if (ReadInput(input) is not { } read)
        {
            return [MalformedParameters];
        }

        var errors = new List<string>();
        CheckRepRange(TopSet, read.TopSetMinReps, read.TopSetMaxReps, errors);

        if (read.BackOffSets < TopSetBackOffParameters.MinBackOffSets)
        {
            errors.Add(Invariant($"Lengvesnių serijų skaičius turi būti bent {TopSetBackOffParameters.MinBackOffSets}"));
        }
        else if (read.BackOffSets > TopSetBackOffParameters.MaxBackOffSets)
        {
            errors.Add(Invariant($"Lengvesnių serijų skaičius {read.BackOffSets} viršija {TopSetBackOffParameters.MaxBackOffSets} ribą"));
        }

        if (!IsFraction(read.BackOffPercentage))
        {
            errors.Add("Lengvesnių serijų svorio dalis turi būti didesnė už 0 ir mažesnė už 1 (0,85 = 85 %)");
        }

        CheckRepRange(BackOff, read.BackOffMinReps, read.BackOffMaxReps, errors);

        // The starting weight, Increment, Deload and Failure limit texts are the double progression ones, word for word.
        var startingWeight = Lithuanian.FormatKg(read.StartingWeight);
        if (read.StartingWeight < 0)
        {
            errors.Add($"Pradinis svoris {startingWeight} negali būti neigiamas");
        }
        else if (read.StartingWeight > SetLimits.MaxKg)
        {
            errors.Add($"Pradinis svoris {startingWeight} viršija {Lithuanian.FormatKg(SetLimits.MaxKg)} ribą");
        }
        else if (read.StartingWeight % SetLimits.WeightStepKg != 0)
        {
            errors.Add($"Pradinis svoris {startingWeight} turi būti nurodytas {Lithuanian.FormatKg(SetLimits.WeightStepKg)} tikslumu");
        }

        if (read.Increment <= TopSetBackOffParameters.IncrementAboveKg)
        {
            errors.Add($"Prieaugis turi būti didesnis už {Lithuanian.FormatKg(TopSetBackOffParameters.IncrementAboveKg)}");
        }
        else if (read.Increment % TargetRounding.PlateStepKg != 0)
        {
            errors.Add($"Prieaugis turi būti {Lithuanian.FormatKg(TargetRounding.PlateStepKg)} kartotinis");
        }

        if (!IsFraction(read.DeloadPercentage))
        {
            errors.Add("Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)");
        }

        if (read.FailureLimit < TopSetBackOffParameters.MinFailureLimit)
        {
            errors.Add(Invariant($"Nesėkmių riba turi būti bent {TopSetBackOffParameters.MinFailureLimit}"));
        }

        if (errors.Count == 0)
        {
            parameters = new TopSetBackOffParameters(
                Weight.FromKg(read.StartingWeight), Weight.FromKg(read.Increment), read.TopSetMinReps, read.TopSetMaxReps,
                read.BackOffSets, read.BackOffPercentage, read.BackOffMinReps, read.BackOffMaxReps, read.DeloadPercentage,
                read.FailureLimit);
        }

        return errors;
    }

    protected override int CountPlannedSets(TopSetBackOffParameters parameters) => TopSets + parameters.BackOffSets;

    protected override Weight StartingTarget(TopSetBackOffParameters parameters) => parameters.StartingWeight;

    protected override int FailureCount(TopSetBackOffState state) => state.FailureCount;

    /// <summary>Failure first, then Increase (or Limit above 500 kg), else Hold. The Base weight is the top set's weight.</summary>
    protected override SchemeDecision<TopSetBackOffState> Decide(
        TopSetBackOffParameters parameters, TopSetBackOffState state, ExerciseLog log)
    {
        var topSet = log.Sets[0];
        var baseWeight = topSet.Weight;
        var failed = log.Sets.Count < CountPlannedSets(parameters)
            || topSet.Reps < parameters.TopSetMinReps
            || log.Sets.Skip(TopSets).Any(set => set.Reps < parameters.BackOffMinReps);

        if (failed)
        {
            var failures = state.FailureCount + 1;
            return failures >= parameters.FailureLimit
                ? Decided(baseWeight - baseWeight * parameters.DeloadPercentage, DecisionCode.Deload, failureCount: 0)
                : Decided(baseWeight, DecisionCode.Failure, failureCount: failures);
        }

        if (topSet.Reps >= parameters.TopSetMaxReps)
        {
            var increased = baseWeight + parameters.Increment;
            return increased > SetLimits.MaxWeight
                ? Decided(SetLimits.MaxWeight, DecisionCode.Limit, failureCount: 0)
                : Decided(increased, DecisionCode.Increase, failureCount: 0);
        }

        return Decided(baseWeight, DecisionCode.Hold, failureCount: 0);
    }

    /// <summary>The range checks and texts of one rep range, the top set's or the back-off sets'.</summary>
    private static void CheckRepRange(string sets, int minReps, int maxReps, List<string> errors)
    {
        var minInRange = minReps is >= SetLimits.MinReps and <= SetLimits.MaxReps;
        var maxInRange = maxReps is >= SetLimits.MinReps and <= SetLimits.MaxReps;
        if (!minInRange)
        {
            errors.Add(Invariant($"{sets} mažiausias pakartojimų skaičius {minReps} turi būti nuo {SetLimits.MinReps} iki {SetLimits.MaxReps}"));
        }

        if (!maxInRange)
        {
            errors.Add(Invariant($"{sets} didžiausias pakartojimų skaičius {maxReps} turi būti nuo {SetLimits.MinReps} iki {SetLimits.MaxReps}"));
        }

        if (minInRange && maxInRange && minReps > maxReps)
        {
            errors.Add(Invariant($"{sets} mažiausias pakartojimų skaičius {minReps} negali būti didesnis už didžiausią {maxReps}"));
        }
    }

    private static bool IsFraction(decimal value) =>
        value > TopSetBackOffParameters.PercentageAbove && value < TopSetBackOffParameters.PercentageBelow;

    private static SchemeDecision<TopSetBackOffState> Decided(Weight target, DecisionCode code, int failureCount) =>
        new(target, code, new TopSetBackOffState { FailureCount = failureCount });

    /// <summary>Null when the input is not a JSON object, misses a required field, has a wrong type or an unknown property.</summary>
    private static ParameterInput? ReadInput(JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        try
        {
            return input.Deserialize<ParameterInput>(StrictInput);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// A coach's input as sent. Weights are plain decimals, not <see cref="Weight"/>, so a negative value reaches the
    /// check instead of failing the read. Only the starting weight and the Increment are required.
    /// </summary>
    private sealed record ParameterInput
    {
        public int TopSetMinReps { get; init; } = TopSetBackOffParameters.DefaultTopSetMinReps;

        public int TopSetMaxReps { get; init; } = TopSetBackOffParameters.DefaultTopSetMaxReps;

        public int BackOffSets { get; init; } = TopSetBackOffParameters.DefaultBackOffSets;

        public decimal BackOffPercentage { get; init; } = TopSetBackOffParameters.DefaultBackOffPercentage;

        public int BackOffMinReps { get; init; } = TopSetBackOffParameters.DefaultBackOffMinReps;

        public int BackOffMaxReps { get; init; } = TopSetBackOffParameters.DefaultBackOffMaxReps;

        public required decimal StartingWeight { get; init; }

        public required decimal Increment { get; init; }

        public decimal DeloadPercentage { get; init; } = TopSetBackOffParameters.DefaultDeloadPercentage;

        public int FailureLimit { get; init; } = TopSetBackOffParameters.DefaultFailureLimit;
    }
}
