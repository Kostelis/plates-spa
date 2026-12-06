namespace Plates.Engine.Tests;

/// <summary>The constructor guards of <see cref="TopSetBackOffParameters"/>: the last safety net behind the parameter check.</summary>
public class TopSetBackOffParametersTests
{
    private static readonly Weight Hundred = Weight.FromKg(100m);
    private static readonly Weight Five = Weight.FromKg(5m);

    private static readonly Dictionary<string, Func<TopSetBackOffParameters>> Invalid = new()
    {
        ["top set min below 1"] = () => new(Hundred, Five, topSetMinReps: 0),
        ["top set min above max"] = () => new(Hundred, Five, topSetMinReps: 6, topSetMaxReps: 5),
        ["top set max above 50"] = () => new(Hundred, Five, topSetMaxReps: 51),
        ["no back-off sets"] = () => new(Hundred, Five, backOffSets: 0),
        ["10 back-off sets"] = () => new(Hundred, Five, backOffSets: 10),
        ["back-off percentage 0"] = () => new(Hundred, Five, backOffPercentage: 0m),
        ["back-off percentage 1"] = () => new(Hundred, Five, backOffPercentage: 1m),
        ["back-off min below 1"] = () => new(Hundred, Five, backOffMinReps: 0),
        ["back-off min above max"] = () => new(Hundred, Five, backOffMinReps: 11, backOffMaxReps: 10),
        ["back-off max above 50"] = () => new(Hundred, Five, backOffMaxReps: 51),
        ["starting weight above 500 kg"] = () => new(Weight.FromKg(505m), Five),
        ["starting weight off the 0,5 kg step"] = () => new(Weight.FromKg(100.3m), Five),
        ["Increment 0"] = () => new(Hundred, Weight.FromKg(0m)),
        ["Increment not a multiple of 2,5 kg"] = () => new(Hundred, Weight.FromKg(2m)),
        ["Deload percentage 0"] = () => new(Hundred, Five, deloadPercentage: 0m),
        ["Deload percentage 1"] = () => new(Hundred, Five, deloadPercentage: 1m),
        ["Failure limit below 1"] = () => new(Hundred, Five, failureLimit: 0),
    };

    public static TheoryData<string> InvalidCases() => [.. Invalid.Keys];

    [Fact]
    public void DefaultsFollowSection4()
    {
        var parameters = new TopSetBackOffParameters(Hundred, Five);

        Assert.Equal(
            (3, 5, 2, 0.85m, 8, 10, 0.10m, 2),
            (parameters.TopSetMinReps, parameters.TopSetMaxReps, parameters.BackOffSets, parameters.BackOffPercentage,
                parameters.BackOffMinReps, parameters.BackOffMaxReps, parameters.DeloadPercentage, parameters.FailureLimit));
    }

    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void RejectsInvalidParameters(string invalid)
    {
        Assert.ThrowsAny<ArgumentException>(Invalid[invalid]);
    }
}
