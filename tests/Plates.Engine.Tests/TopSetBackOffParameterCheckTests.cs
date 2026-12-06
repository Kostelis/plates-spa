using System.Text.Json;
using static Plates.Engine.Tests.TopSetBackOff;

namespace Plates.Engine.Tests;

/// <summary>Program creation with the section 4 scheme: its own parameter check with Lithuanian errors and defaults.</summary>
public class TopSetBackOffParameterCheckTests
{
    private const string Malformed = "Netinkami schemos parametrai";

    [Fact]
    public void OnlyStartingWeightAndIncrement_FillInTheSection4Defaults()
    {
        var valid = TryCreate("""{ "startingWeight": 100, "increment": 5 }""", out var parameters, out var errors);

        Assert.True(valid);
        Assert.Empty(errors);
        Assert.Equal(3, parameters.GetProperty("topSetMinReps").GetInt32());
        Assert.Equal(5, parameters.GetProperty("topSetMaxReps").GetInt32());
        Assert.Equal(2, parameters.GetProperty("backOffSets").GetInt32());
        Assert.Equal(0.85m, parameters.GetProperty("backOffPercentage").GetDecimal());
        Assert.Equal(8, parameters.GetProperty("backOffMinReps").GetInt32());
        Assert.Equal(10, parameters.GetProperty("backOffMaxReps").GetInt32());
        Assert.Equal(100m, parameters.GetProperty("startingWeight").GetDecimal());
        Assert.Equal(5m, parameters.GetProperty("increment").GetDecimal());
        Assert.Equal(0.1m, parameters.GetProperty("deloadPercentage").GetDecimal());
        Assert.Equal(2, parameters.GetProperty("failureLimit").GetInt32());
    }

    [Fact]
    public void ExplicitValues_AreKept()
    {
        var valid = TryCreate(
            """
            { "topSetMinReps": 2, "topSetMaxReps": 4, "backOffSets": 3, "backOffPercentage": 0.8, "backOffMinReps": 6,
              "backOffMaxReps": 12, "startingWeight": 80.5, "increment": 2.5, "deloadPercentage": 0.2, "failureLimit": 3 }
            """,
            out var parameters, out _);

        Assert.True(valid);
        Assert.Equal(2, parameters.GetProperty("topSetMinReps").GetInt32());
        Assert.Equal(4, parameters.GetProperty("topSetMaxReps").GetInt32());
        Assert.Equal(3, parameters.GetProperty("backOffSets").GetInt32());
        Assert.Equal(0.8m, parameters.GetProperty("backOffPercentage").GetDecimal());
        Assert.Equal(6, parameters.GetProperty("backOffMinReps").GetInt32());
        Assert.Equal(12, parameters.GetProperty("backOffMaxReps").GetInt32());
        Assert.Equal(80.5m, parameters.GetProperty("startingWeight").GetDecimal());
        Assert.Equal(2.5m, parameters.GetProperty("increment").GetDecimal());
        Assert.Equal(0.2m, parameters.GetProperty("deloadPercentage").GetDecimal());
        Assert.Equal(3, parameters.GetProperty("failureLimit").GetInt32());
    }

    [Theory]
    [InlineData("""{ "topSetMinReps": 1, "topSetMaxReps": 1, "backOffSets": 1, "backOffPercentage": 0.01, "backOffMinReps": 1, "backOffMaxReps": 1, "startingWeight": 0, "increment": 2.5, "deloadPercentage": 0.01, "failureLimit": 1 }""")]
    [InlineData("""{ "topSetMinReps": 50, "topSetMaxReps": 50, "backOffSets": 9, "backOffPercentage": 0.99, "backOffMinReps": 50, "backOffMaxReps": 50, "startingWeight": 500, "increment": 10, "deloadPercentage": 0.99, "failureLimit": 3 }""")]
    [InlineData("""{ "STARTINGWEIGHT": 102.5, "Increment": 5, "backoffsets": 3 }""")]
    public void AcceptsEdgeValuesAndAnyNameCase(string json)
    {
        Assert.True(TryCreate(json, out _, out var errors));
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("""{ "topSetMinReps": 0, "startingWeight": 100, "increment": 5 }""", "Sunkiausios serijos mažiausias pakartojimų skaičius 0 turi būti nuo 1 iki 50")]
    [InlineData("""{ "topSetMaxReps": 51, "startingWeight": 100, "increment": 5 }""", "Sunkiausios serijos didžiausias pakartojimų skaičius 51 turi būti nuo 1 iki 50")]
    [InlineData("""{ "topSetMinReps": 6, "startingWeight": 100, "increment": 5 }""", "Sunkiausios serijos mažiausias pakartojimų skaičius 6 negali būti didesnis už didžiausią 5")]
    [InlineData("""{ "backOffSets": 0, "startingWeight": 100, "increment": 5 }""", "Lengvesnių serijų skaičius turi būti bent 1")]
    [InlineData("""{ "backOffSets": 10, "startingWeight": 100, "increment": 5 }""", "Lengvesnių serijų skaičius 10 viršija 9 ribą")]
    [InlineData("""{ "backOffPercentage": 0, "startingWeight": 100, "increment": 5 }""", "Lengvesnių serijų svorio dalis turi būti didesnė už 0 ir mažesnė už 1 (0,85 = 85 %)")]
    [InlineData("""{ "backOffPercentage": 1, "startingWeight": 100, "increment": 5 }""", "Lengvesnių serijų svorio dalis turi būti didesnė už 0 ir mažesnė už 1 (0,85 = 85 %)")]
    [InlineData("""{ "backOffMinReps": 0, "startingWeight": 100, "increment": 5 }""", "Lengvesnių serijų mažiausias pakartojimų skaičius 0 turi būti nuo 1 iki 50")]
    [InlineData("""{ "backOffMaxReps": 51, "startingWeight": 100, "increment": 5 }""", "Lengvesnių serijų didžiausias pakartojimų skaičius 51 turi būti nuo 1 iki 50")]
    [InlineData("""{ "backOffMinReps": 11, "startingWeight": 100, "increment": 5 }""", "Lengvesnių serijų mažiausias pakartojimų skaičius 11 negali būti didesnis už didžiausią 10")]
    [InlineData("""{ "startingWeight": -5, "increment": 5 }""", "Pradinis svoris -5 kg negali būti neigiamas")]
    [InlineData("""{ "startingWeight": 505, "increment": 5 }""", "Pradinis svoris 505 kg viršija 500 kg ribą")]
    [InlineData("""{ "startingWeight": 100.3, "increment": 5 }""", "Pradinis svoris 100,3 kg turi būti nurodytas 0,5 kg tikslumu")]
    [InlineData("""{ "startingWeight": 100, "increment": 0 }""", "Prieaugis turi būti didesnis už 0 kg")]
    [InlineData("""{ "startingWeight": 100, "increment": -2.5 }""", "Prieaugis turi būti didesnis už 0 kg")]
    [InlineData("""{ "startingWeight": 100, "increment": 2 }""", "Prieaugis turi būti 2,5 kg kartotinis")]
    [InlineData("""{ "startingWeight": 100, "increment": 5, "deloadPercentage": 0 }""", "Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)")]
    [InlineData("""{ "startingWeight": 100, "increment": 5, "deloadPercentage": 1 }""", "Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)")]
    [InlineData("""{ "startingWeight": 100, "increment": 5, "failureLimit": 0 }""", "Nesėkmių riba turi būti bent 1")]
    public void RejectsAnInvalidValue_WithItsText(string json, string expected)
    {
        Assert.False(TryCreate(json, out _, out var errors));
        Assert.Equal([expected], errors);
    }

    [Fact]
    public void ReturnsEveryError_InParameterOrder()
    {
        Assert.False(TryCreate(
            """{ "topSetMinReps": 6, "backOffSets": 0, "startingWeight": -5, "increment": 2, "failureLimit": 0 }""",
            out _, out var errors));

        Assert.Equal(
            [
                "Sunkiausios serijos mažiausias pakartojimų skaičius 6 negali būti didesnis už didžiausią 5",
                "Lengvesnių serijų skaičius turi būti bent 1",
                "Pradinis svoris -5 kg negali būti neigiamas",
                "Prieaugis turi būti 2,5 kg kartotinis",
                "Nesėkmių riba turi būti bent 1",
            ],
            errors);
    }

    [Theory]
    [InlineData("[100, 5]")]
    [InlineData("null")]
    [InlineData("""{ "startingWeight": 100 }""")]
    [InlineData("""{ "startingWeight": "100", "increment": 5 }""")]
    [InlineData("""{ "startingWeight": 100, "increment": 5, "backOffSets": 2.5 }""")]
    [InlineData("""{ "startingWeight": 100, "increment": 5, "topSetReps": 5 }""")]
    public void RejectsJsonThatDoesNotFitTheParameters(string json)
    {
        Assert.False(TryCreate(json, out _, out var errors));
        Assert.Equal([Malformed], errors);
    }

    [Theory]
    [InlineData("""{ "startingWeight": 100, "increment": 5 }""", 3)]
    [InlineData("""{ "startingWeight": 100, "increment": 5, "backOffSets": 3 }""", 4)]
    [InlineData("""{ "startingWeight": 100, "increment": 5, "backOffSets": 9 }""", 10)]
    public void PlannedSets_AreTheTopSetPlusTheBackOffSets(string json, int expected)
    {
        TryCreate(json, out var parameters, out _);

        Assert.Equal(expected, NewEngine().PlannedSets(new ProgramExercise(ExerciseId, TopSetBackOffScheme.SchemeKey, parameters)));
    }

    [Fact]
    public void Start_TakesTheStartingWeightUnrounded_WithNoFailures()
    {
        TryCreate("""{ "startingWeight": 101.5, "increment": 5 }""", out var parameters, out _);

        var start = NewEngine().Start(new ProgramExercise(ExerciseId, TopSetBackOffScheme.SchemeKey, parameters));

        Assert.Equal(Weight.FromKg(101.5m), start.Target);
        Assert.Equal(0, start.SchemeState.GetProperty("failureCount").GetInt32());
    }
}
