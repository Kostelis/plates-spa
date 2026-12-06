namespace Plates.Engine;

/// <summary>A coach's settings for one exercise under top set with back-off sets (design document section 4).</summary>
/// <remarks>
/// The back-off percentage and the back-off maximum are stored for a later client page; no rule reads them (slice 18).
/// The constructor's guards are a last safety net; program creation first checks a coach's input against the same
/// constants (these, <see cref="SetLimits"/> and <see cref="TargetRounding.PlateStepKg"/>), with Lithuanian errors
/// (<see cref="TopSetBackOffScheme"/>).
/// </remarks>
public sealed class TopSetBackOffParameters
{
    public const int MinBackOffSets = 1;

    /// <summary>With the top set, at most 10 sets, the double progression maximum.</summary>
    public const int MaxBackOffSets = 9;

    public const int MinFailureLimit = 1;

    /// <summary>The Increment must be above this (exclusive).</summary>
    public const decimal IncrementAboveKg = 0m;

    /// <summary>The back-off and Deload percentages must be above this (exclusive).</summary>
    public const decimal PercentageAbove = 0m;

    /// <summary>The back-off and Deload percentages must be below this (exclusive).</summary>
    public const decimal PercentageBelow = 1m;

    public const int DefaultTopSetMinReps = 3;
    public const int DefaultTopSetMaxReps = 5;
    public const int DefaultBackOffSets = 2;
    public const decimal DefaultBackOffPercentage = 0.85m;
    public const int DefaultBackOffMinReps = 8;
    public const int DefaultBackOffMaxReps = 10;
    public const decimal DefaultDeloadPercentage = 0.10m;
    public const int DefaultFailureLimit = 2;

    public TopSetBackOffParameters(
        Weight startingWeight,
        Weight increment,
        int topSetMinReps = DefaultTopSetMinReps,
        int topSetMaxReps = DefaultTopSetMaxReps,
        int backOffSets = DefaultBackOffSets,
        decimal backOffPercentage = DefaultBackOffPercentage,
        int backOffMinReps = DefaultBackOffMinReps,
        int backOffMaxReps = DefaultBackOffMaxReps,
        decimal deloadPercentage = DefaultDeloadPercentage,
        int failureLimit = DefaultFailureLimit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(topSetMinReps, SetLimits.MinReps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(topSetMinReps, topSetMaxReps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(topSetMaxReps, SetLimits.MaxReps);
        ArgumentOutOfRangeException.ThrowIfLessThan(backOffSets, MinBackOffSets);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(backOffSets, MaxBackOffSets);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(backOffPercentage, PercentageAbove);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(backOffPercentage, PercentageBelow);
        ArgumentOutOfRangeException.ThrowIfLessThan(backOffMinReps, SetLimits.MinReps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(backOffMinReps, backOffMaxReps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(backOffMaxReps, SetLimits.MaxReps);
        if (startingWeight > SetLimits.MaxWeight || startingWeight.Kg % SetLimits.WeightStepKg != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startingWeight), startingWeight,
                $"Starting weight must be at most {SetLimits.MaxKg} kg, in {SetLimits.WeightStepKg} kg steps.");
        }

        if (increment.Kg <= IncrementAboveKg || increment.Kg % TargetRounding.PlateStepKg != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(increment), increment, $"Increment must be a positive multiple of {TargetRounding.PlateStepKg} kg.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(deloadPercentage, PercentageAbove);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(deloadPercentage, PercentageBelow);
        ArgumentOutOfRangeException.ThrowIfLessThan(failureLimit, MinFailureLimit);

        TopSetMinReps = topSetMinReps;
        TopSetMaxReps = topSetMaxReps;
        BackOffSets = backOffSets;
        BackOffPercentage = backOffPercentage;
        BackOffMinReps = backOffMinReps;
        BackOffMaxReps = backOffMaxReps;
        StartingWeight = startingWeight;
        Increment = increment;
        DeloadPercentage = deloadPercentage;
        FailureLimit = failureLimit;
    }

    public int TopSetMinReps { get; }

    public int TopSetMaxReps { get; }

    public int BackOffSets { get; }

    public decimal BackOffPercentage { get; }

    public int BackOffMinReps { get; }

    public int BackOffMaxReps { get; }

    public Weight StartingWeight { get; }

    public Weight Increment { get; }

    public decimal DeloadPercentage { get; }

    public int FailureLimit { get; }
}
