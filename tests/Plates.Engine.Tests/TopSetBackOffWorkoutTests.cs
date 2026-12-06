using static Plates.Engine.Tests.TopSetBackOff;

namespace Plates.Engine.Tests;

/// <summary>The section 4 scheme through a whole workout: the unchanged validator (rule 1) checks it, and it sits beside double progression.</summary>
public class TopSetBackOffWorkoutTests
{
    [Fact]
    public void AFourthSet_IsRejectedByTheValidator()
    {
        var result = NewEngine().Progress(
            new WorkoutInput([Bench()], DoubleProgression.Now, [TopAndBackOff(100m, 5, 85m, 10, 10, 10)]),
            new Dictionary<Guid, ExerciseState> { [ExerciseId] = State(recordKg: null) });

        Assert.Equal([new ValidationError(ExerciseId, null, "Pratime atlikta 4 serijos, programoje numatytos 3")], result.Errors);
        Assert.Empty(result.Outcomes);
    }

    [Fact]
    public void TwoSets_AreValidInput_AndAFailure()
    {
        var result = NewEngine().Progress(
            new WorkoutInput([Bench()], DoubleProgression.Now, [TopAndBackOff(100m, 5, 85m, 10)]),
            new Dictionary<Guid, ExerciseState> { [ExerciseId] = State(recordKg: null) });

        Assert.Empty(result.Errors);
        Assert.Equal(DecisionCode.Failure, result.Outcomes[ExerciseId].Code);
    }

    [Fact]
    public void EachExerciseIsDecidedByItsOwnScheme_InOneWorkout()
    {
        var result = NewEngine().Progress(
            new WorkoutInput(
                [DoubleProgression.Squat(), Bench()],
                DoubleProgression.Now,
                [
                    // Double progression: not every set at 8 → Hold.
                    DoubleProgression.Log(DoubleProgression.Set(60m, 8), DoubleProgression.Set(60m, 8), DoubleProgression.Set(60m, 7)),
                    // Top set with back-off sets: the top set at 5, back-off sets at their min → Increase.
                    TopAndBackOff(100m, 5, 85m, 8, 8),
                ]),
            new Dictionary<Guid, ExerciseState>
            {
                [DoubleProgression.ExerciseId] = DoubleProgression.State(recordKg: null),
                [ExerciseId] = State(recordKg: null),
            });

        Assert.Empty(result.Errors);
        Assert.Equal((Weight.FromKg(60m), DecisionCode.Hold),
            (result.Outcomes[DoubleProgression.ExerciseId].Target, result.Outcomes[DoubleProgression.ExerciseId].Code));
        Assert.Equal((Weight.FromKg(105m), DecisionCode.Increase),
            (result.Outcomes[ExerciseId].Target, result.Outcomes[ExerciseId].Code));
    }
}
