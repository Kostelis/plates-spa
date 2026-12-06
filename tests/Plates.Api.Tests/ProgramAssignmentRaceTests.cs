using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>
/// <c>PUT /clients/{clientId}/program</c> sent twice at once for the same client: the state rows' unique index and
/// concurrency token let only one write them; the other gets 409, never 500 (slice 13's known limitation).
/// </summary>
[Collection(ApiCollection.Name)]
public class ProgramAssignmentRaceTests(PlatesApiFactory factory)
{
    private const string DoubleProgression = "double-progression";
    private const string ProgramChanged = "Kliento programa ką tik pakeista. Bandykite dar kartą.";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;

    /// <summary>The squat's starting weight in each test's two programs, in program order.</summary>
    private static readonly decimal[] SquatStarts = [60m, 80m];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The client has no state rows yet: both requests insert the same (client, exercise) rows.</summary>
    [Fact]
    public async Task TwoFirstAssignmentsInParallel_EachAnswer204Or409_Never500()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        Guid[] programs = [await CreateProgramAsync(coach, SquatStarts[0]), await CreateProgramAsync(coach, SquatStarts[1])];

        HttpResponseMessage[] responses;
        using (factory.Gate.Arm("INSERT INTO \"ExerciseStates\"", 2))
        {
            responses = await AssignInParallelAsync(coach, gym.Client.Id, programs);
        }

        await AssertOneWriterWonAsync(gym.Client.Id, programs, responses);
    }

    /// <summary>The client's rows exist from an earlier assignment: both requests update the same rows.</summary>
    [Fact]
    public async Task TwoReassignmentsInParallel_EachAnswer204Or409_Never500()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        Guid[] programs = [await CreateProgramAsync(coach, SquatStarts[0]), await CreateProgramAsync(coach, SquatStarts[1])];
        Assert.Equal(HttpStatusCode.NoContent,
            (await coach.PutAsJsonAsync($"/clients/{gym.Client.Id}/program", new { programId = programs[0] }, Ct)).StatusCode);

        HttpResponseMessage[] responses;
        using (factory.Gate.Arm("UPDATE \"ExerciseStates\"", 2))
        {
            responses = await AssignInParallelAsync(coach, gym.Client.Id, programs);
        }

        await AssertOneWriterWonAsync(gym.Client.Id, programs, responses);
    }

    /// <summary>
    /// Each response is 204 or 409 (with the Lithuanian text), at least one 204; the active program and the squat's Target
    /// are those of a program that got 204.
    /// </summary>
    private async Task AssertOneWriterWonAsync(Guid clientId, Guid[] programs, HttpResponseMessage[] responses)
    {
        Assert.DoesNotContain(responses, r => r.StatusCode == HttpStatusCode.InternalServerError);
        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict }));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        foreach (var refused in responses.Where(r => r.StatusCode == HttpStatusCode.Conflict))
        {
            Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
            Assert.Equal(ProgramChanged, (await refused.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!.Detail);
        }

        var assigned = programs.Where((_, i) => responses[i].StatusCode == HttpStatusCode.NoContent).ToList();
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var activeProgramId = await db.Users.IgnoreQueryFilters()
            .Where(u => u.Id == clientId).Select(u => u.ActiveProgramId).SingleAsync(Ct);
        Assert.Contains(activeProgramId!.Value, assigned);
        var squat = await db.ExerciseStates.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(s => s.ClientId == clientId && s.ExerciseId == Squat, Ct);
        Assert.Equal(SquatStarts[Array.IndexOf(programs, activeProgramId.Value)], squat.Target);
    }

    /// <summary>Starts both assignments together, after both are ready; the responses are in program order.</summary>
    private static async Task<HttpResponseMessage[]> AssignInParallelAsync(HttpClient coach, Guid clientId, Guid[] programs)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = programs.Select(async programId =>
        {
            await start.Task;
            return await coach.PutAsJsonAsync($"/clients/{clientId}/program", new { programId }, Ct);
        }).ToList();
        start.SetResult();
        return await Task.WhenAll(sent);
    }

    /// <summary>A squat and bench program whose squat starts at the given weight, so the winner can be told apart.</summary>
    private static async Task<Guid> CreateProgramAsync(HttpClient coach, decimal squatStart)
    {
        var response = await coach.PostAsJsonAsync("/programs", new
        {
            name = $"Jėga {squatStart}",
            exercises = new object[]
            {
                new { exerciseId = Squat, schemeKey = DoubleProgression, parameters = new { sets = 3, minReps = 5, maxReps = 8, startingWeight = squatStart, increment = 5m } },
                new { exerciseId = Bench, schemeKey = DoubleProgression, parameters = new { sets = 3, minReps = 6, maxReps = 10, startingWeight = 47.5m, increment = 2.5m } },
            },
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedProgram>(Ct))!.Id;
    }

    private sealed record CreatedProgram(Guid Id);
}
