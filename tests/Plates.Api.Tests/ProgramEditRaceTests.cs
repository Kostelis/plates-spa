using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>
/// <c>PUT /programs/{programId}</c> at the same time as another write: sent twice at once for the same program, only one
/// edit is saved, the other gets 409, never 500, and the stored program is exactly the winner's body; with an assignment
/// of the same program, the assigned client still gets a state for every exercise.
/// </summary>
[Collection(ApiCollection.Name)]
public class ProgramEditRaceTests(PlatesApiFactory factory)
{
    private const string DoubleProgression = "double-progression";
    private const string ProgramChanged = "Programa ką tik pakeista. Bandykite dar kartą.";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TwoEditsOfTheSameProgramInParallel_One200AndOne409_TheProgramIsTheWinnersBody()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramAsync((CatalogueExercises.Squat, ProgressTestApi.StartingAt(60m)));
        await coach.AssignAsync(gym.Client.Id, programId);

        // Different names, different exercises in different order, each adding a state the other does not.
        object[] bodies =
        [
            new
            {
                name = "Jėga B",
                exercises = new[] { Entry(CatalogueExercises.BenchPress, 47.5m), Entry(CatalogueExercises.Squat, 70m) },
            },
            new
            {
                name = "Jėga C",
                exercises = new[] { Entry(CatalogueExercises.Squat, 80m), Entry(CatalogueExercises.Deadlift, 100m) },
            },
        ];

        HttpResponseMessage[] responses;
        using (factory.Gate.Arm("DELETE FROM \"ProgramExercises\"", 2))
        {
            responses = await EditInParallelAsync(coach, programId, bodies);
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        var refused = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.Equal(ProgramChanged, (await refused.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!.Detail);

        var winner = Array.FindIndex(responses, r => r.StatusCode == HttpStatusCode.OK);
        (string Name, (Guid ExerciseId, decimal Start)[] Exercises) expected = winner == 0
            ? ("Jėga B", [(CatalogueExercises.BenchPress, 47.5m), (CatalogueExercises.Squat, 70m)])
            : ("Jėga C", [(CatalogueExercises.Squat, 80m), (CatalogueExercises.Deadlift, 100m)]);
        var stored = Assert.Single((await coach.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!);
        Assert.Equal(expected.Name, stored.Name);
        Assert.Equal(expected.Exercises, stored.Exercises.Select(e => (e.ExerciseId, e.Parameters.StartingWeight)));

        // Only the winner's added exercise has a state: the loser's state insert was rolled back with its edit.
        var targets = (await (await factory.CreateClientForAsync(gym.Client)).GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
        Assert.Equal(expected.Exercises.Select(e => e.ExerciseId), targets.Select(t => t.ExerciseId));
    }

    /// <summary>
    /// An edit that adds an exercise is held just before it writes; meanwhile the coach assigns the same program to
    /// another client. However the two interleave, that client ends with a state for every exercise of the stored
    /// program, so their Targets load.
    /// </summary>
    [Fact]
    public async Task AnAssignmentDuringAnEditThatAddsAnExercise_TheClientGetsAStateForEveryExerciseOfTheStoredProgram()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramAsync((CatalogueExercises.Squat, ProgressTestApi.StartingAt(60m)));
        await coach.AssignAsync(gym.Client.Id, programId);
        var secondClient = await factory.AddClientAsync(gym);

        HttpResponseMessage edited, assigned;
        using (var hold = factory.Gate.Hold("DELETE FROM \"ProgramExercises\""))
        {
            var edit = coach.PutAsJsonAsync($"/programs/{programId}", new
            {
                name = "Jėga B",
                exercises = new[] { Entry(CatalogueExercises.Squat, 60m), Entry(CatalogueExercises.BenchPress, 47.5m) },
            }, Ct);
            await hold.Arrived.WaitAsync(TimeSpan.FromSeconds(10), Ct);

            var assign = coach.PutAsJsonAsync($"/clients/{secondClient.Id}/program", new { programId }, Ct);
            await DoneOrWaitingForALockAsync(assign);
            hold.Release();
            (edited, assigned) = (await edit, await assign);
        }

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, assigned.StatusCode);
        var stored = Assert.Single((await coach.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!);
        Assert.Equal([CatalogueExercises.Squat, CatalogueExercises.BenchPress], stored.Exercises.Select(e => e.ExerciseId));

        await using (var db = factory.CreateDbContext(GymContext.Anonymous))
        {
            var stateExercises = await db.ExerciseStates.IgnoreQueryFilters()
                .Where(s => s.ClientId == secondClient.Id).Select(s => s.ExerciseId).ToListAsync(Ct);
            Assert.All(stored.Exercises, e => Assert.Contains(e.ExerciseId, stateExercises));
        }

        var targets = await (await factory.CreateClientForAsync(secondClient)).GetAsync("/me/targets", Ct);
        Assert.Equal(HttpStatusCode.OK, targets.StatusCode);
        Assert.Equal(stored.Exercises.Select(e => e.ExerciseId),
            (await targets.Content.ReadFromJsonAsync<TargetItem[]>(Ct))!.Select(t => t.ExerciseId));
    }

    /// <summary>
    /// Waits until the request has answered or some database session of this test database waits for a row lock, so
    /// the test does not release the held edit before the assignment has done what it can.
    /// </summary>
    private async Task DoneOrWaitingForALockAsync(Task request)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        while (!request.IsCompleted)
        {
            var waiting = await db.Database
                .SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'""")
                .SingleAsync(Ct);
            if (waiting > 0)
            {
                return;
            }

            Assert.True(DateTimeOffset.UtcNow < deadline, "The assignment neither answered nor waited for a lock within 10 s.");
            await Task.Delay(50, Ct);
        }
    }

    /// <summary>Starts both edits together, after both are ready; the responses are in body order.</summary>
    private static async Task<HttpResponseMessage[]> EditInParallelAsync(HttpClient coach, Guid programId, object[] bodies)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = bodies.Select(async body =>
        {
            await start.Task;
            return await coach.PutAsJsonAsync($"/programs/{programId}", body, Ct);
        }).ToList();
        start.SetResult();
        return await Task.WhenAll(sent);
    }

    private static object Entry(Guid exerciseId, decimal startingWeight) =>
        new { exerciseId, schemeKey = DoubleProgression, parameters = ProgressTestApi.StartingAt(startingWeight) };

    private sealed record ProgramItem(Guid Id, string Name, ProgramExerciseItem[] Exercises);

    private sealed record ProgramExerciseItem(Guid ExerciseId, ParametersItem Parameters);

    private sealed record ParametersItem(decimal StartingWeight);
}
