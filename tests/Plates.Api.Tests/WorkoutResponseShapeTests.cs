using System.Net;
using System.Net.Http.Json;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;
using static Plates.Api.Tests.Infrastructure.ProgressTestApi;

namespace Plates.Api.Tests;

/// <summary>
/// Slice 16 extends the workout result with the workout's Date and each exercise's name, the shape the coach's decisions
/// list reuses. <c>POST /workouts</c> returns it alike on all three paths: saved (201), replayed (200) and the race
/// winner's result reloaded (200).
/// </summary>
[Collection(ApiCollection.Name)]
public class WorkoutResponseShapeTests(PlatesApiFactory factory)
{
    /// <summary>The SQL the gate holds: the workout's INSERT, sent after every read of the request.</summary>
    private const string WorkoutInsert = "INSERT INTO \"Workouts\"";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;

    private static readonly OutcomeItem[] Expected =
    [
        new(Bench, "Spaudimas gulint", 50m, "Increase", IncreaseReason, 0, 63.3m),
        new(Squat, "Pritūpimas", 65m, "Increase", IncreaseReason, 0, 76.0m),
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Saved201_CarriesTheWorkoutDate_AndEveryExercisesName()
    {
        var client = await ClientWithProgramAsync();
        var date = DateTimeOffset.UtcNow.AddDays(-1);
        var workoutId = Guid.NewGuid();

        var response = await client.PostWorkoutAsync(workoutId, date, (Bench, Sets(47.5m, 10, 10, 10)), (Squat, Sets(60m, 8, 8, 8)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await AssertResultAsync(response, workoutId, date);
    }

    [Fact]
    public async Task Replay200_CarriesTheSameDateAndNames()
    {
        var client = await ClientWithProgramAsync();
        var date = DateTimeOffset.UtcNow.AddDays(-1);
        var workoutId = Guid.NewGuid();
        var saved = await client.PostWorkoutAsync(workoutId, date, (Bench, Sets(47.5m, 10, 10, 10)), (Squat, Sets(60m, 8, 8, 8)));
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);

        var replay = await client.PostWorkoutAsync(workoutId, date, (Bench, Sets(47.5m, 10, 10, 10)), (Squat, Sets(60m, 8, 8, 8)));

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        await AssertResultAsync(replay, workoutId, date);
    }

    [Fact]
    public async Task RaceWinnerReload200_CarriesTheSameDateAndNames()
    {
        var client = await ClientWithProgramAsync();
        var date = DateTimeOffset.UtcNow.AddDays(-1);
        var workoutId = Guid.NewGuid();
        const int Requests = 4;

        HttpResponseMessage[] responses;
        using (factory.Gate.Arm(WorkoutInsert, Requests))
        {
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var sent = Enumerable.Range(0, Requests).Select(async _ =>
            {
                await start.Task;
                return await client.PostWorkoutAsync(workoutId, date, (Bench, Sets(47.5m, 10, 10, 10)), (Squat, Sets(60m, 8, 8, 8)));
            }).ToList();
            start.SetResult();
            responses = await Task.WhenAll(sent);
        }

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(Requests - 1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        foreach (var response in responses)
        {
            await AssertResultAsync(response, workoutId, date);
        }
    }

    private async Task<HttpClient> ClientWithProgramAsync()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, SquatParameters), (Bench, BenchParameters)));
        return await factory.CreateClientForAsync(gym.Client);
    }

    /// <summary>The response carries the workout ID, the date and <see cref="Expected"/>, compared by value.</summary>
    private static async Task AssertResultAsync(HttpResponseMessage response, Guid workoutId, DateTimeOffset date)
    {
        var item = (await response.Content.ReadFromJsonAsync<WorkoutItem>(Ct))!;
        Assert.Equal((workoutId, DateOnly.FromDateTime(date.UtcDateTime)), (item.WorkoutId, item.Date));
        Assert.Equal(Expected, item.Exercises);
    }
}
