namespace Plates.Engine;

/// <summary>A coach's settings for one exercise under double progression.</summary>
/// <remarks>
/// The constructor's guards are a last safety net; program creation first checks a coach's input against the same
/// constants (these, <see cref="SetLimits"/> and <see cref="TargetRounding.PlateStepKg"/>), with Lithuanian errors
/// (<see cref="DoubleProgressionScheme"/>).
/// </remarks>
public sealed class DoubleProgressionParameters
{
    public const int MinSets = 1;
    public const int MaxSets = 10;
    public const int MinFailureLimit = 1;

    /// <summary>The Increment must be above this (exclusive).</summary>
    public const decimal IncrementAboveKg = 0m;

    /// <summary>The Deload percentage must be above this (exclusive).</summary>
    public const decimal DeloadPercentageAbove = 0m;

    /// <summary>The Deload percentage must be below this (exclusive).</summary>
    public const decimal DeloadPercentageBelow = 1m;

    public const decimal DefaultDeloadPercentage = 0.10m;
    public const int DefaultFailureLimit = 2;

    public DoubleProgressionParameters(
        int sets,
        int minReps,
        int maxReps,
        Weight startingWeight,
        Weight increment,
        decimal deloadPercentage = DefaultDeloadPercentage,
        int failureLimit = DefaultFailureLimit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sets, MinSets);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sets, MaxSets);
        ArgumentOutOfRangeException.ThrowIfLessThan(minReps, SetLimits.MinReps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minReps, maxReps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxReps, SetLimits.MaxReps);
        if (startingWeight > SetLimits.MaxWeight || startingWeight.Kg % SetLimits.WeightStepKg != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startingWeight), startingWeight,
                $"Starting weight must be at most {SetLimits.MaxKg} kg, in {SetLimits.WeightStepKg} kg steps.");
        }

        if (increment.Kg <= IncrementAboveKg || increment.Kg % TargetRounding.PlateStepKg != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(increment), increment, $"Increment must be a positive multiple of {TargetRounding.PlateStepKg} kg.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(deloadPercentage, DeloadPercentageAbove);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(deloadPercentage, DeloadPercentageBelow);
        ArgumentOutOfRangeException.ThrowIfLessThan(failureLimit, MinFailureLimit);

        Sets = sets;
        MinReps = minReps;
        MaxReps = maxReps;
        StartingWeight = startingWeight;
        Increment = increment;
        DeloadPercentage = deloadPercentage;
        FailureLimit = failureLimit;
    }

    public int Sets { get; }

    public int MinReps { get; }

    public int MaxReps { get; }

    public Weight StartingWeight { get; }

    public Weight Increment { get; }

    public decimal DeloadPercentage { get; }

    public int FailureLimit { get; }
}
