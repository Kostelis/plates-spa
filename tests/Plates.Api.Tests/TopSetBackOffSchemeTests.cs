using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;
using static Plates.Api.Tests.Infrastructure.TopSetBackOffTestApi;

namespace Plates.Api.Tests;

/// <summary>
/// The design document's section 4 check through the API (slice 18): the second scheme, registered with one line, works
/// with the unchanged endpoints, validator and database schema.
/// </summary>
[Collection(ApiCollection.Name)]
public class TopSetBackOffSchemeTests(PlatesApiFactory factory)
{
    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CreateProgram_Returns201_WithTheStoredParameters_DefaultsFilledIn()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostProgramAsync((Bench, TopSetBackOff, TopSetBenchParameters));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var exercise = Assert.Single(body.RootElement.GetProperty("exercises").EnumerateArray());
        Assert.Equal(TopSetBackOff, exercise.GetProperty("schemeKey").GetString());
        Assert.Equal(
            new StoredParameters(3, 5, 2, 0.85m, 8, 10, 100m, 5m, 0.1m, 2),
            exercise.GetProperty("parameters").Deserialize<StoredParameters>(JsonSerializerOptions.Web));
    }

    [Fact]
    public async Task CreateProgram_WithInvalidParameters_Returns400_WithTheSchemesErrors_AndSavesNothing()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostProgramAsync(
            (Squat, ProgressTestApi.DoubleProgression, ProgressTestApi.SquatParameters),
            (Bench, TopSetBackOff, new { topSetMinReps = 6, backOffSets = 0, startingWeight = 100.3m, increment = 5m }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            [
                new ProgramError(1, Bench, "Sunkiausios serijos mažiausias pakartojimų skaičius 6 negali būti didesnis už didžiausią 5"),
                new ProgramError(1, Bench, "Lengvesnių serijų skaičius turi būti bent 1"),
                new ProgramError(1, Bench, "Pradinis svoris 100,3 kg turi būti nurodytas 0,5 kg tikslumu"),
            ],
            (await response.Content.ReadFromJsonAsync<ProgramProblem>(Ct))!.Errors);
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        Assert.Equal(0, await db.Programs.IgnoreQueryFilters().CountAsync(p => p.TenantId == gym.Id, Ct));
    }

    [Fact]
    public async Task Assigned_TheTargetsShowTheStartingWeightAnd3PlannedSets()
    {
        var (_, client) = await ClientWithBenchAsync();

        var targets = (await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;

        var bench = Assert.Single(targets);
        Assert.Equal((Bench, TopSetBackOff, 3, 100m, (decimal?)null), (bench.ExerciseId, bench.SchemeKey, bench.Sets, bench.Target, bench.Record));
    }

    [Fact]
    public async Task Submit_TopSetAtItsMax_Increases_AndTheNextTargetsShow105Kg()
    {
        var (_, client) = await ClientWithBenchAsync();

        var result = await factory.SubmitSucceedsAtAsync(client, TimeSpan.FromSeconds(-10), null,
            (Bench, [(100m, 5), (85m, 10), (85m, 9)]));

        Assert.Equal([new OutcomeItem(Bench, "Spaudimas gulint", 105m, "Increase", ProgressTestApi.IncreaseReason, 0, 116.7m)], result.Exercises);
        var bench = Assert.Single((await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!);
        Assert.Equal((105m, (decimal?)116.7m), (bench.Target, bench.Record));
    }

    [Fact]
    public async Task TwoFailures_ReadTheStoredSchemeState_AndDeloadTo90Kg()
    {
        var (_, client) = await ClientWithBenchAsync();

        var first = await factory.SubmitSucceedsAtAsync(client, TimeSpan.FromSeconds(-20), null,
            (Bench, [(100m, 2), (85m, 10), (85m, 10)]));
        var second = await factory.SubmitSucceedsAtAsync(client, TimeSpan.FromSeconds(-10), null,
            (Bench, [(100m, 2), (85m, 10), (85m, 10)]));

        Assert.Equal([new OutcomeItem(Bench, "Spaudimas gulint", 100m, "Failure", ProgressTestApi.FailureReason, 1, 113.3m)], first.Exercises);
        Assert.Equal([new OutcomeItem(Bench, "Spaudimas gulint", 90m, "Deload", ProgressTestApi.DeloadReason, 0, 113.3m)], second.Exercises);
    }

    [Fact]
    public async Task AFourthSet_IsRejectedByTheExistingValidator_AndNothingChanges()
    {
        var (gym, client) = await ClientWithBenchAsync();

        var (response, _) = await factory.SubmitAtAsync(client, TimeSpan.FromSeconds(-10), null,
            (Bench, [(100m, 5), (85m, 10), (85m, 10), (85m, 10)]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(
            [new ErrorItem(Bench, null, "Pratime atlikta 4 serijos, programoje numatytos 3")],
            body.RootElement.GetProperty("errors").Deserialize<ErrorItem[]>(JsonSerializerOptions.Web)!);
        Assert.Equal(0, await factory.CountWorkoutsAsync(gym.Client.Id));
        var bench = Assert.Single((await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!);
        Assert.Equal(100m, bench.Target);
    }

    [Fact]
    public async Task OneProgram_WithBothSchemes_DecidesEachExerciseByItsOwnScheme()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramWithSchemesAsync(
            (Squat, ProgressTestApi.DoubleProgression, ProgressTestApi.SquatParameters),
            (Bench, TopSetBackOff, TopSetBenchParameters));
        await coach.AssignAsync(gym.Client.Id, programId);
        var client = await factory.CreateClientForAsync(gym.Client);

        var result = await factory.SubmitSucceedsAtAsync(client, TimeSpan.FromSeconds(-10), null,
            (Squat, [(60m, 8), (60m, 8), (60m, 7)]),
            (Bench, [(100m, 5), (85m, 8), (85m, 8)]));

        Assert.Equal(
            [
                new OutcomeItem(Squat, "Pritūpimas", 60m, "Hold", ProgressTestApi.HoldReason, 0, 76.0m),
                new OutcomeItem(Bench, "Spaudimas gulint", 105m, "Increase", ProgressTestApi.IncreaseReason, 0, 116.7m),
            ],
            result.Exercises);
    }

    /// <summary>A seeded Gym whose client has a program with only the section 4 bench press assigned.</summary>
    private async Task<(SeededGym Gym, HttpClient Client)> ClientWithBenchAsync()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramWithSchemesAsync((Bench, TopSetBackOff, TopSetBenchParameters));
        await coach.AssignAsync(gym.Client.Id, programId);
        return (gym, await factory.CreateClientForAsync(gym.Client));
    }

    private sealed record StoredParameters(
        int TopSetMinReps, int TopSetMaxReps, int BackOffSets, decimal BackOffPercentage, int BackOffMinReps, int BackOffMaxReps,
        decimal StartingWeight, decimal Increment, decimal DeloadPercentage, int FailureLimit);

    private sealed record ProgramError(int? ExerciseIndex, Guid? ExerciseId, string Message);

    private sealed record ProgramProblem(int Status, ProgramError[] Errors);
}
