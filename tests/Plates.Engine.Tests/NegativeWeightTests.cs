namespace Plates.Engine.Tests;

/// <summary>
/// The error for a negative set weight (decision A, slice 14). <see cref="Weight"/> cannot hold a negative value, so the
/// API checks for one before building engine input and takes the error from the engine, with the engine's set ordinal.
/// </summary>
public class NegativeWeightTests
{
    private static readonly Guid ExerciseId = Guid.Parse("5a6b7c8d-9e0f-4a1b-8c2d-3e4f5a6b7c8d");

    [Fact]
    public void TheSecondSetGetsTheSection3Text_WithItsExerciseAndSetNumber()
    {
        var error = WorkoutValidator.NegativeWeight(ExerciseId, 2, -5m);

        Assert.Equal(new ValidationError(ExerciseId, 2, "2-osios serijos svoris -5 kg negali būti neigiamas"), error);
    }

    [Theory]
    [InlineData(1, "1-osios serijos svoris -5 kg negali būti neigiamas")]
    [InlineData(3, "3-iosios serijos svoris -5 kg negali būti neigiamas")]
    [InlineData(13, "13-osios serijos svoris -5 kg negali būti neigiamas")]
    public void TheOrdinalAgreesWithTheSetNumber(int setNumber, string expected)
    {
        Assert.Equal(expected, WorkoutValidator.NegativeWeight(ExerciseId, setNumber, -5m).Message);
    }

    [Theory]
    [InlineData("-2.5", "1-osios serijos svoris -2,5 kg negali būti neigiamas")]
    [InlineData("-0.5", "1-osios serijos svoris -0,5 kg negali būti neigiamas")]
    [InlineData("-60.00", "1-osios serijos svoris -60 kg negali būti neigiamas")]
    public void TheWeightIsWrittenInLithuanian_WithAPlainHyphen(string kg, string expected)
    {
        Assert.Equal(expected, WorkoutValidator.NegativeWeight(ExerciseId, 1, decimal.Parse(kg, System.Globalization.CultureInfo.InvariantCulture)).Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void AWeightThatIsNotNegativeThrows(int kg)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WorkoutValidator.NegativeWeight(ExerciseId, 1, kg));
    }
}
