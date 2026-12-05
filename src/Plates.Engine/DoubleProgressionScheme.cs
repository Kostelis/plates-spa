using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using static System.FormattableString;

namespace Plates.Engine;

/// <summary>Double progression: add reps up to the top of the range, then add the Increment; repeated failures lower the weight by the Deload percentage.</summary>
public sealed class DoubleProgressionScheme(RecordCalculator? records = null)
    : ProgressionSchemeBase<DoubleProgressionParameters, DoubleProgressionState>(records)
{
    public const string SchemeKey = "double-progression";

    /// <summary>Every set planned was done and each reached the minimum reps.</summary>
    private const SetEvaluation Passed = SetEvaluation.AllSetsDone | SetEvaluation.MinReached;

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

    protected override IReadOnlyList<string> CheckParameters(JsonElement input, out DoubleProgressionParameters? parameters)
    {
        parameters = null;
        if (ReadInput(input) is not { } read)
        {
            return [MalformedParameters];
        }

        var errors = new List<string>();
        if (read.Sets < DoubleProgressionParameters.MinSets)
        {
            errors.Add(Invariant($"Serijų skaičius turi būti bent {DoubleProgressionParameters.MinSets}"));
        }
        else if (read.Sets > DoubleProgressionParameters.MaxSets)
        {
            errors.Add(Invariant($"Serijų skaičius {read.Sets} viršija {DoubleProgressionParameters.MaxSets} ribą"));
        }

        var minRepsInRange = read.MinReps is >= SetLimits.MinReps and <= SetLimits.MaxReps;
        var maxRepsInRange = read.MaxReps is >= SetLimits.MinReps and <= SetLimits.MaxReps;
        if (!minRepsInRange)
        {
            errors.Add(Invariant($"Mažiausias pakartojimų skaičius {read.MinReps} turi būti nuo {SetLimits.MinReps} iki {SetLimits.MaxReps}"));
        }

        if (!maxRepsInRange)
        {
            errors.Add(Invariant($"Didžiausias pakartojimų skaičius {read.MaxReps} turi būti nuo {SetLimits.MinReps} iki {SetLimits.MaxReps}"));
        }

        if (minRepsInRange && maxRepsInRange && read.MinReps > read.MaxReps)
        {
            errors.Add(Invariant($"Mažiausias pakartojimų skaičius {read.MinReps} negali būti didesnis už didžiausią {read.MaxReps}"));
        }

        var startingWeight = FormatKg(read.StartingWeight);
        if (read.StartingWeight < 0)
        {
            errors.Add($"Pradinis svoris {startingWeight} negali būti neigiamas");
        }
        else if (read.StartingWeight > SetLimits.MaxKg)
        {
            errors.Add($"Pradinis svoris {startingWeight} viršija {FormatKg(SetLimits.MaxKg)} ribą");
        }
        else if (read.StartingWeight % SetLimits.WeightStepKg != 0)
        {
            errors.Add($"Pradinis svoris {startingWeight} turi būti nurodytas {FormatKg(SetLimits.WeightStepKg)} tikslumu");
        }

        if (read.Increment <= DoubleProgressionParameters.IncrementAboveKg)
        {
            errors.Add($"Prieaugis turi būti didesnis už {FormatKg(DoubleProgressionParameters.IncrementAboveKg)}");
        }
        else if (read.Increment % TargetRounding.PlateStepKg != 0)
        {
            errors.Add($"Prieaugis turi būti {FormatKg(TargetRounding.PlateStepKg)} kartotinis");
        }

        // Text 10 stays fixed: its example („0,1 = 10 %“) is not a limit.
        if (read.DeloadPercentage <= DoubleProgressionParameters.DeloadPercentageAbove
            || read.DeloadPercentage >= DoubleProgressionParameters.DeloadPercentageBelow)
        {
            errors.Add("Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)");
        }

        if (read.FailureLimit < DoubleProgressionParameters.MinFailureLimit)
        {
            errors.Add(Invariant($"Nesėkmių riba turi būti bent {DoubleProgressionParameters.MinFailureLimit}"));
        }

        if (errors.Count == 0)
        {
            parameters = new DoubleProgressionParameters(
                read.Sets, read.MinReps, read.MaxReps, Weight.FromKg(read.StartingWeight), Weight.FromKg(read.Increment),
                read.DeloadPercentage, read.FailureLimit);
        }

        return errors;
    }

    protected override int CountPlannedSets(DoubleProgressionParameters parameters) => parameters.Sets;

    protected override Weight StartingTarget(DoubleProgressionParameters parameters) => parameters.StartingWeight;

    protected override int FailureCount(DoubleProgressionState state) => state.FailureCount;

    protected override SchemeDecision<DoubleProgressionState> Decide(
        DoubleProgressionParameters parameters, DoubleProgressionState state, ExerciseLog log)
    {
        var baseWeight = log.Sets.Min(set => set.Weight);
        var increased = baseWeight + parameters.Increment;
        var failures = state.FailureCount + 1;
        var evaluation = Evaluate(parameters, log.Sets);
        var failed = (evaluation & Passed) != Passed;

        return evaluation switch
        {
            _ when failed && failures >= parameters.FailureLimit =>
                Decided(baseWeight - baseWeight * parameters.DeloadPercentage, DecisionCode.Deload, failureCount: 0),
            _ when failed =>
                Decided(baseWeight, DecisionCode.Failure, failureCount: failures),
            Passed | SetEvaluation.MaxReached when increased > SetLimits.MaxWeight =>
                Decided(SetLimits.MaxWeight, DecisionCode.Limit, failureCount: 0),
            Passed | SetEvaluation.MaxReached =>
                Decided(increased, DecisionCode.Increase, failureCount: 0),
            Passed =>
                Decided(baseWeight, DecisionCode.Hold, failureCount: 0),
            _ => throw new UnreachableException($"Unexpected set evaluation {evaluation}."),
        };
    }

    private static SetEvaluation Evaluate(DoubleProgressionParameters parameters, IReadOnlyList<LoggedSet> sets)
    {
        var evaluation = SetEvaluation.None;
        if (sets.Count >= parameters.Sets)
        {
            evaluation |= SetEvaluation.AllSetsDone;
        }

        if (sets.All(set => set.Reps >= parameters.MinReps))
        {
            evaluation |= SetEvaluation.MinReached;
        }

        if (sets.All(set => set.Reps >= parameters.MaxReps))
        {
            evaluation |= SetEvaluation.MaxReached;
        }

        return evaluation;
    }

    private static SchemeDecision<DoubleProgressionState> Decided(Weight target, DecisionCode code, int failureCount) =>
        new(target, code, new DoubleProgressionState { FailureCount = failureCount });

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

    /// <summary>„60,3 kg“; a negative number keeps a plain hyphen („-5 kg“), not the culture's minus sign.</summary>
    private static string FormatKg(decimal kg) =>
        (kg < 0 ? "-" : "") + Weight.FromKg(Math.Abs(kg)).ToString("G", Lithuanian.Culture);

    /// <summary>
    /// A coach's input as sent. Weights are plain decimals, not <see cref="Weight"/>, so a negative value reaches the
    /// check instead of failing the read.
    /// </summary>
    private sealed record ParameterInput
    {
        public required int Sets { get; init; }

        public required int MinReps { get; init; }

        public required int MaxReps { get; init; }

        public required decimal StartingWeight { get; init; }

        public required decimal Increment { get; init; }

        public decimal DeloadPercentage { get; init; } = DoubleProgressionParameters.DefaultDeloadPercentage;

        public int FailureLimit { get; init; } = DoubleProgressionParameters.DefaultFailureLimit;
    }
}
