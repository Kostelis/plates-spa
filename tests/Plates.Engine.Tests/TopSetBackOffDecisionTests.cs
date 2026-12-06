using static Plates.Engine.Tests.TopSetBackOff;

namespace Plates.Engine.Tests;

/// <summary>
/// The section 4 scheme's decisions (slice 18): Failure first (fewer sets than planned, the top set below its minimum,
/// a back-off set below its minimum), then Increase or Limit (the top set at its maximum), else Hold. Base weight is the
/// top set's weight; rounding (rule 6) and records (rule 7) come from the shared pipeline.
/// </summary>
public class TopSetBackOffDecisionTests
{
    // --- Increase ---

    [Fact]
    public void TopSetAtItsMax_Increases_ResetsTheCounter_AndUsesTheSharedReason()
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null, failureCount: 1), TopAndBackOff(100m, 5, 85m, 10, 9));

        Assert.Equal(Weight.FromKg(105m), outcome.Target);
        Assert.Equal(DecisionCode.Increase, outcome.Code);
        // Known limitation of the section 4 check: the reason is the shared double progression sentence.
        Assert.Equal("Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.", outcome.Reason);
        Assert.Equal(0, outcome.FailureCount);
        Assert.Equal(Weight.FromKg(116.7m), outcome.Record);
    }

    [Fact]
    public void TopSetAboveItsMax_Increases()
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null), TopAndBackOff(100m, 6, 85m, 8, 8));

        Assert.Equal(Weight.FromKg(105m), outcome.Target);
        Assert.Equal(DecisionCode.Increase, outcome.Code);
    }

    [Fact]
    public void BackOffSetsBelowTheirMax_DoNotStopAnIncrease()
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null), TopAndBackOff(100m, 5, 85m, 8, 8));

        Assert.Equal(DecisionCode.Increase, outcome.Code);
    }

    [Fact]
    public void TheFirstWorkoutAfterAssignment_HasNoSchemeStateYet()
    {
        var outcome = NewEngine().Progress(Bench(), new ExerciseState(null, null), TopAndBackOff(100m, 5, 85m, 10, 10));

        Assert.Equal(Weight.FromKg(105m), outcome.Target);
        Assert.Equal(DecisionCode.Increase, outcome.Code);
        Assert.Equal(0, outcome.FailureCount);
    }

    // --- Hold ---

    [Fact]
    public void TopSetBelowItsMax_Holds_AtTheTopSetWeight_AndResetsTheCounter()
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null, failureCount: 1), TopAndBackOff(100m, 4, 85m, 8, 8));

        Assert.Equal(Weight.FromKg(100m), outcome.Target);
        Assert.Equal(DecisionCode.Hold, outcome.Code);
        Assert.Equal(0, outcome.FailureCount);
        Assert.Equal(Weight.FromKg(113.3m), outcome.Record);
    }

    [Fact]
    public void BackOffSetsAtTheirMax_DoNotIncrease_AndCanSetTheRecord()
    {
        // Top set 100 × 3 → 110,0; back-off 85 × 10 → 113,3.
        var outcome = NewEngine().Progress(Bench(), State(recordKg: 100m), TopAndBackOff(100m, 3, 85m, 10, 10));

        Assert.Equal(Weight.FromKg(100m), outcome.Target);
        Assert.Equal(DecisionCode.Hold, outcome.Code);
        Assert.Equal(Weight.FromKg(113.3m), outcome.Record);
    }

    [Fact]
    public void TheTargetIsRoundedDown_OnHold()
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null), TopAndBackOff(101m, 4, 85m, 8, 8));

        Assert.Equal(Weight.FromKg(100m), outcome.Target);
        Assert.Equal(DecisionCode.Hold, outcome.Code);
    }

    // --- Failure and Deload ---

    [Theory]
    [InlineData(5, new[] { 10 })] // fewer sets than planned
    [InlineData(2, new[] { 10, 10 })] // top set below its min
    [InlineData(5, new[] { 7, 10 })] // the first back-off set below its min
    [InlineData(5, new[] { 10, 7 })] // the second back-off set below its min
    public void AFailure_KeepsTheTopSetWeight_AndCountsIt(int topReps, int[] backOffReps)
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: 120m), TopAndBackOff(100m, topReps, 85m, backOffReps));

        Assert.Equal(Weight.FromKg(100m), outcome.Target);
        Assert.Equal(DecisionCode.Failure, outcome.Code);
        Assert.Equal(1, outcome.FailureCount);
        Assert.Equal(Weight.FromKg(120m), outcome.Record);
    }

    [Fact]
    public void ReachingTheFailureLimit_Deloads_RoundedDown()
    {
        // 102,5 kg − 10 % = 92,25 kg → 90 kg.
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null, failureCount: 1), TopAndBackOff(102.5m, 2, 87.5m, 10, 10));

        Assert.Equal(Weight.FromKg(90m), outcome.Target);
        Assert.Equal(DecisionCode.Deload, outcome.Code);
        Assert.Equal(0, outcome.FailureCount);
    }

    [Fact]
    public void ACustomFailureLimit_IsRespected()
    {
        var bench = Exercise(new TopSetBackOffParameters(startingWeight: Weight.FromKg(100m), increment: Weight.FromKg(5m), failureLimit: 3));

        var outcome = NewEngine().Progress(bench, State(recordKg: null, failureCount: 1), TopAndBackOff(100m, 2, 85m, 10, 10));

        Assert.Equal(Weight.FromKg(100m), outcome.Target);
        Assert.Equal(DecisionCode.Failure, outcome.Code);
        Assert.Equal(2, outcome.FailureCount);
    }

    // --- Limit ---

    [Fact]
    public void AnIncreaseAbove500Kg_IsCappedAtTheLimit()
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null, failureCount: 1), TopAndBackOff(497.5m, 5, 422.5m, 8, 8));

        Assert.Equal(Weight.FromKg(500m), outcome.Target);
        Assert.Equal(DecisionCode.Limit, outcome.Code);
        Assert.Equal("Pasiekta 500 kg riba – automatinė progresija sustabdyta, sprendžia treneris.", outcome.Reason);
        Assert.Equal(0, outcome.FailureCount);
        Assert.Equal(Weight.FromKg(580.4m), outcome.Record);
    }

    [Fact]
    public void AnIncreaseToExactly500Kg_IsAnIncrease()
    {
        var outcome = NewEngine().Progress(Bench(), State(recordKg: null), TopAndBackOff(495m, 5, 420m, 8, 8));

        Assert.Equal(Weight.FromKg(500m), outcome.Target);
        Assert.Equal(DecisionCode.Increase, outcome.Code);
    }
}
