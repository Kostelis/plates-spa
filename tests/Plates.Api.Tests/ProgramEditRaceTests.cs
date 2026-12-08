using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>
/// <c>PUT /programs/{programId}</c> sent twice at once for the same program: only one edit is saved, the other gets 409,
/// never 500, and the stored program is exactly the winner's body.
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
        var expected = winner == 0
            ? ("Jėga B", new[] { (CatalogueExercises.BenchPress, 47.5m), (CatalogueExercises.Squat, 70m) })
            : ("Jėga C", new[] { (CatalogueExercises.Squat, 80m), (CatalogueExercises.Deadlift, 100m) });
        var stored = Assert.Single((await coach.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!);
        Assert.Equal(expected.Item1, stored.Name);
        Assert.Equal(expected.Item2, stored.Exercises.Select(e => (e.ExerciseId, e.Parameters.StartingWeight)));

        // Only the winner's added exercise has a state: the loser's state insert was rolled back with its edit.
        var targets = (await (await factory.CreateClientForAsync(gym.Client)).GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
        Assert.Equal(expected.Item2.Select(e => e.Item1), targets.Select(t => t.ExerciseId));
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
