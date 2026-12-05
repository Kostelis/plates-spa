using System.Text.Json;

namespace Plates.Engine.Tests;

/// <summary>Program creation: the engine checks a scheme's parameter JSON and returns every error in Lithuanian.</summary>
public class DoubleProgressionParameterCheckTests
{
    private const string Malformed = "Netinkami schemos parametrai";

    [Fact]
    public void ValidInput_ReturnsNormalizedParameters_WithTheDefaultsFilledIn()
    {
        var valid = TryCreate("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""",
            out var parameters, out var errors);

        Assert.True(valid);
        Assert.Empty(errors);
        Assert.Equal(3, parameters.GetProperty("sets").GetInt32());
        Assert.Equal(5, parameters.GetProperty("minReps").GetInt32());
        Assert.Equal(8, parameters.GetProperty("maxReps").GetInt32());
        Assert.Equal(60m, parameters.GetProperty("startingWeight").GetDecimal());
        Assert.Equal(5m, parameters.GetProperty("increment").GetDecimal());
        Assert.Equal(0.1m, parameters.GetProperty("deloadPercentage").GetDecimal());
        Assert.Equal(2, parameters.GetProperty("failureLimit").GetInt32());
    }

    [Fact]
    public void NormalizedParameters_AreReadByTheScheme()
    {
        TryCreate("""{ "sets": 4, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""", out var parameters, out _);
        var engine = DoubleProgression.NewEngine();

        Assert.Equal(4, engine.PlannedSets(new ProgramExercise(DoubleProgression.ExerciseId, DoubleProgressionScheme.SchemeKey, parameters)));
    }

    [Theory]
    [InlineData("""{ "sets": 1, "minReps": 1, "maxReps": 1, "startingWeight": 0, "increment": 2.5, "deloadPercentage": 0.01, "failureLimit": 1 }""")]
    [InlineData("""{ "sets": 5, "minReps": 50, "maxReps": 50, "startingWeight": 500, "increment": 10, "deloadPercentage": 0.99, "failureLimit": 3 }""")]
    [InlineData("""{ "SETS": 3, "MinReps": 5, "maxreps": 8, "startingWeight": 62.5, "increment": 5 }""")]
    [InlineData("""{ "sets": 10, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""")]
    public void AcceptsEdgeValuesAndAnyNameCase(string json)
    {
        Assert.True(TryCreate(json, out _, out var errors));
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("""{ "sets": 0, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""", "Serijų skaičius turi būti bent 1")]
    [InlineData("""{ "sets": 11, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""", "Serijų skaičius 11 viršija 10 ribą")]
    [InlineData("""{ "sets": 3, "minReps": 0, "maxReps": 8, "startingWeight": 60, "increment": 5 }""", "Mažiausias pakartojimų skaičius 0 turi būti nuo 1 iki 50")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 51, "startingWeight": 60, "increment": 5 }""", "Didžiausias pakartojimų skaičius 51 turi būti nuo 1 iki 50")]
    [InlineData("""{ "sets": 3, "minReps": 9, "maxReps": 8, "startingWeight": 60, "increment": 5 }""", "Mažiausias pakartojimų skaičius 9 negali būti didesnis už didžiausią 8")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": -5, "increment": 5 }""", "Pradinis svoris -5 kg negali būti neigiamas")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 505, "increment": 5 }""", "Pradinis svoris 505 kg viršija 500 kg ribą")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60.3, "increment": 5 }""", "Pradinis svoris 60,3 kg turi būti nurodytas 0,5 kg tikslumu")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 0 }""", "Prieaugis turi būti didesnis už 0 kg")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": -2.5 }""", "Prieaugis turi būti didesnis už 0 kg")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 2 }""", "Prieaugis turi būti 2,5 kg kartotinis")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5, "deloadPercentage": 0 }""", "Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5, "deloadPercentage": 1 }""", "Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5, "failureLimit": 0 }""", "Nesėkmių riba turi būti bent 1")]
    public void RejectsAnInvalidValue_WithItsText(string json, string expected)
    {
        Assert.False(TryCreate(json, out _, out var errors));
        Assert.Equal([expected], errors);
    }

    [Theory]
    [InlineData("[3, 5, 8]")]
    [InlineData("null")]
    [InlineData("""{ "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""")]
    [InlineData("""{ "sets": "3", "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""")]
    [InlineData("""{ "sets": 3.5, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5 }""")]
    [InlineData("""{ "sets": 3, "minReps": 5, "maxReps": 8, "startingWeight": 60, "increment": 5, "failureLimt": 3 }""")]
    public void RejectsJsonThatDoesNotFitTheParameters(string json)
    {
        Assert.False(TryCreate(json, out _, out var errors));
        Assert.Equal([Malformed], errors);
    }

    [Fact]
    public void RejectsMissingParameters()
    {
        var engine = DoubleProgression.NewEngine();

        Assert.False(engine.TryCreateParameters(DoubleProgressionScheme.SchemeKey, default, out _, out var errors));
        Assert.Equal([Malformed], errors);
    }

    [Fact]
    public void ReturnsEveryError_InParameterOrder()
    {
        var valid = TryCreate(
            """{ "sets": 0, "minReps": 0, "maxReps": 51, "startingWeight": 60.3, "increment": 2, "deloadPercentage": 1, "failureLimit": 0 }""",
            out _, out var errors);

        Assert.False(valid);
        Assert.Equal(
            [
                "Serijų skaičius turi būti bent 1",
                "Mažiausias pakartojimų skaičius 0 turi būti nuo 1 iki 50",
                "Didžiausias pakartojimų skaičius 51 turi būti nuo 1 iki 50",
                "Pradinis svoris 60,3 kg turi būti nurodytas 0,5 kg tikslumu",
                "Prieaugis turi būti 2,5 kg kartotinis",
                "Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)",
                "Nesėkmių riba turi būti bent 1",
            ],
            errors);
    }

    [Theory]
    [InlineData("double-progression", true)]
    [InlineData("pyramid", false)]
    [InlineData("Double-Progression", false)]
    public void KnowsOnlyRegisteredSchemes(string key, bool expected)
    {
        Assert.Equal(expected, DoubleProgression.NewEngine().HasScheme(key));
    }

    [Theory]
    [InlineData(505)]
    [InlineData(60.3)]
    public void ConstructorRejectsStartingWeightOutsideSetLimits(decimal startingWeightKg)
    {
        Assert.ThrowsAny<ArgumentException>(() => new DoubleProgressionParameters(
            sets: 3, minReps: 5, maxReps: 8, startingWeight: Weight.FromKg(startingWeightKg), increment: Weight.FromKg(5m)));
    }

    [Fact]
    public void ConstructorRejectsMoreSetsThanTheCeiling()
    {
        Assert.ThrowsAny<ArgumentException>(() => new DoubleProgressionParameters(
            sets: 11, minReps: 5, maxReps: 8, startingWeight: Weight.FromKg(60m), increment: Weight.FromKg(5m)));
    }

    private static bool TryCreate(string json, out JsonElement parameters, out IReadOnlyList<string> errors) =>
        DoubleProgression.NewEngine().TryCreateParameters(
            DoubleProgressionScheme.SchemeKey, JsonDocument.Parse(json).RootElement, out parameters, out errors);
}
