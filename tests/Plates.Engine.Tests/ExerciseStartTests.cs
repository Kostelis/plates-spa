using static Plates.Engine.Tests.DoubleProgression;

namespace Plates.Engine.Tests;

/// <summary>Starting an exercise on assignment: the Target and scheme state a client begins with.</summary>
public class ExerciseStartTests
{
    [Fact]
    public void Start_TargetIsTheStartingWeight()
    {
        var start = NewEngine().Start(Squat());

        Assert.Equal(Weight.FromKg(60m), start.Target);
    }

    [Fact]
    public void Start_TargetIsTheStartingWeightAsEntered_NotRounded()
    {
        // 61 kg is a valid 0,5 kg step but not a 2,5 kg plate step; assignment does not round it.
        var exercise = Exercise(new DoubleProgressionParameters(
            sets: 3, minReps: 5, maxReps: 8, startingWeight: Weight.FromKg(61m), increment: Weight.FromKg(5m)));

        var start = NewEngine().Start(exercise);

        Assert.Equal(Weight.FromKg(61m), start.Target);
    }

    [Fact]
    public void Start_SchemeStateHasNoFailures()
    {
        var start = NewEngine().Start(Squat());

        Assert.Equal(0, start.SchemeState.GetProperty("failureCount").GetInt32());
    }

    [Fact]
    public void Start_SchemeStateFeedsTheNextWorkout_AFailureCountsOne()
    {
        var start = NewEngine().Start(Squat());

        var outcome = NewEngine().Progress(Squat(), new ExerciseState(Record: null, start.SchemeState), Log(Set(60m, 4), Set(60m, 4), Set(60m, 4)));

        Assert.Equal(DecisionCode.Failure, outcome.Code);
        Assert.Equal(1, outcome.FailureCount);
    }

    [Fact]
    public void Start_RejectsAnUnknownSchemeKey()
    {
        var exercise = Squat() with { SchemeKey = "top-set-back-off" };

        var error = Assert.Throws<ArgumentException>(() => NewEngine().Start(exercise));
        Assert.Contains("top-set-back-off", error.Message);
    }
}
