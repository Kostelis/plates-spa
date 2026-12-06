using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>
/// <c>POST /workouts</c> resubmitted: the same workout ID returns the saved result (200) and never progresses twice, also
/// when the requests arrive at once; two different workouts racing on the same state cannot both progress (409). The
/// lookup is scoped to the caller.
/// </summary>
[Collection(ApiCollection.Name)]
public class WorkoutResubmitTests(PlatesApiFactory factory)
{
    private const string DoubleProgression = "double-progression";

    private const string IncreaseReason = "Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.";
    private const string FailureReason = "Ne visose serijose pasiektas minimumas – svoris nekeičiamas.";

    private const string ConcurrentWorkout = "Tuo pačiu metu išsaugota kita treniruotė. Pateikite treniruotę dar kartą.";

    /// <summary>The SQL the gate holds: the workout's INSERT, sent after every read of the request.</summary>
    private const string WorkoutInsert = "INSERT INTO \"Workouts\"";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;

    /// <summary>The section 3 increase: 60 × 8, 8, 8 → 65 kg, Record 76.</summary>
    private static readonly (decimal Kg, int Reps)[] IncreaseSets = [(60m, 8), (60m, 8), (60m, 8)];

    /// <summary>The section 3 failure: 60 × 7, 6, 4 → 60 kg, Failure counter 1, Record 74.</summary>
    private static readonly (decimal Kg, int Reps)[] FailureSets = [(60m, 7), (60m, 6), (60m, 4)];

    private static readonly Outcome IncreaseOutcome = new(Squat, 65m, "Increase", IncreaseReason, 0, 76.0m);

    private static readonly Outcome FailureOutcome = new(Squat, 60m, "Failure", FailureReason, 1, 74.0m);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- Resubmit ---

    [Fact]
    public async Task AResubmit_Returns200WithTheSavedResult_WithoutRunningTheEngine()
    {
        var (gym, client) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        var first = await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstResult = await ReadResultAsync(first);
        // A state the engine would decide differently from: a replay that ran the engine would change it.
        await SetStateAsync(gym.Client.Id, Squat, target: 100m, record: 120m, failureCount: 1);

        var second = await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondResult = await ReadResultAsync(second);
        Assert.Equal(workoutId, secondResult.WorkoutId);
        Assert.Equal(firstResult.Exercises, secondResult.Exercises);
        Assert.Equal([IncreaseOutcome], secondResult.Exercises);
        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((100m, (decimal?)120m, 1), (state.Target, state.Record, FailureCountOf(state)));
        Assert.Equal(1, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Theory]
    [InlineData("other sets")]
    [InlineData("other date")]
    public async Task AResubmitWithADifferentBody_ReturnsTheSavedResult_AndChangesNothing(string difference)
    {
        var (gym, client) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets))).StatusCode);

        var response = difference == "other sets"
            ? await SubmitAsync(client, workoutId, Today, (Squat, FailureSets), (Bench, [(47.5m, 10), (47.5m, 10), (47.5m, 10)]))
            : await SubmitAsync(client, workoutId, Today.AddDays(-3), (Squat, IncreaseSets));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([IncreaseOutcome], (await ReadResultAsync(response)).Exercises);
        var squat = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((65m, (decimal?)76.0m, 0), (squat.Target, squat.Record, FailureCountOf(squat)));
        var bench = await StateAsync(gym.Client.Id, Bench);
        Assert.Equal((47.5m, (decimal?)null, 0), (bench.Target, bench.Record, FailureCountOf(bench)));
        var saved = Assert.Single(await WorkoutsOfAsync(gym.Client.Id));
        Assert.Equal(DateOnly.FromDateTime(Today.DateTime), saved.Date);
        var exercise = Assert.Single(saved.Exercises);
        Assert.Equal(Squat, exercise.ExerciseId);
        Assert.Equal([(1, 60m, 8), (2, 60m, 8), (3, 60m, 8)], exercise.Sets.OrderBy(s => s.Number).Select(s => (s.Number, s.Weight, s.Reps)));
    }

    [Fact]
    public async Task AResubmitWithAnIncompleteBody_ReturnsTheSavedResult()
    {
        var (gym, client) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets))).StatusCode);

        // Only the workout ID: no date, no exercises.
        var response = await PostJsonAsync(client, $$"""{"workoutId":"{{workoutId}}"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([IncreaseOutcome], (await ReadResultAsync(response)).Exercises);
        Assert.Equal(1, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task AResubmitAfterTheProgramWasReplaced_ReturnsTheSavedResult()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await AssignSucceedsAsync(coach, gym.Client.Id, await CreateProgramAsync(coach, (Squat, SquatParameters), (Bench, BenchParameters)));
        var client = await factory.CreateClientForAsync(gym.Client);
        var workoutId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets))).StatusCode);
        // The squat is not in the new program: a new workout with it would be „Pratimo nėra programoje“.
        await AssignSucceedsAsync(coach, gym.Client.Id, await CreateProgramAsync(coach, (Bench, BenchParameters)));

        var response = await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([IncreaseOutcome], (await ReadResultAsync(response)).Exercises);
        Assert.Equal(1, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task AResubmitWithNoActiveProgram_ReturnsTheSavedResult()
    {
        var (gym, client) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets))).StatusCode);
        // No endpoint removes an assignment; a new workout now would be „Jums nepriskirta programa“.
        await using (var db = factory.CreateDbContext(GymContext.Anonymous))
        {
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == gym.Client.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.ActiveProgramId, (Guid?)null), Ct);
        }

        var response = await SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([IncreaseOutcome], (await ReadResultAsync(response)).Exercises);
        Assert.Equal(1, await CountWorkoutsAsync(gym.Client.Id));
    }

    // --- Parallel ---

    /// <summary>
    /// The gate holds every request's workout INSERT until all 8 have read the state, so none of them can find the others'
    /// workout by the lookup: the unique index decides, and the losers return the winner's saved result.
    /// </summary>
    [Fact]
    public async Task TheSameWorkoutSentInParallel_ProgressesOnce_AndEveryResponseCarriesTheSavedResult()
    {
        var (gym, client) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        const int Requests = 8;

        HttpResponseMessage[] responses;
        using (factory.Gate.Arm(WorkoutInsert, Requests))
        {
            responses = await InParallelAsync([.. Enumerable.Range(0, Requests)
                .Select(_ => (Func<Task<HttpResponseMessage>>)(() => SubmitAsync(client, workoutId, Today, (Squat, IncreaseSets))))]);
        }

        Assert.DoesNotContain(responses, r => r.StatusCode == HttpStatusCode.InternalServerError);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(Requests - 1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        foreach (var response in responses)
        {
            var result = await ReadResultAsync(response);
            Assert.Equal(workoutId, result.WorkoutId);
            Assert.Equal([IncreaseOutcome], result.Exercises);
        }

        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((65m, (decimal?)76.0m, 0), (state.Target, state.Record, FailureCountOf(state)));
        Assert.Equal(1, await CountWorkoutsAsync(gym.Client.Id));
    }

    /// <summary>
    /// The gate holds both workouts' INSERT until both have read the same state; the concurrency token lets only one of
    /// them update it. The loser is rolled back whole, so its workout ID is free for a resubmit.
    /// </summary>
    [Fact]
    public async Task TwoDifferentWorkoutsInParallel_OneSucceeds_TheOtherGets409_AndTheLoserCanResubmit()
    {
        var (gym, client) = await ClientWithProgramAsync();
        var increaseId = Guid.NewGuid();
        var failureId = Guid.NewGuid();

        HttpResponseMessage[] responses;
        using (factory.Gate.Arm(WorkoutInsert, 2))
        {
            responses = await InParallelAsync(
                () => SubmitAsync(client, increaseId, Today, (Squat, IncreaseSets)),
                () => SubmitAsync(client, failureId, Today, (Squat, FailureSets)));
        }

        Assert.DoesNotContain(responses, r => r.StatusCode == HttpStatusCode.InternalServerError);
        var winner = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        await AssertProblemAsync(loser, HttpStatusCode.Conflict, ConcurrentWorkout);

        // The saved workout and the state are the winner's.
        var won = await ReadResultAsync(winner);
        var wonOutcome = Assert.Single(won.Exercises);
        Assert.Equal(won.WorkoutId == increaseId ? IncreaseOutcome : FailureOutcome, wonOutcome);
        var saved = Assert.Single(await WorkoutsOfAsync(gym.Client.Id));
        Assert.Equal(won.WorkoutId, saved.ClientWorkoutId);
        var savedExercise = Assert.Single(saved.Exercises);
        Assert.Equal((wonOutcome.Target, wonOutcome.Code, wonOutcome.FailureCount, wonOutcome.Record),
            (savedExercise.Target, savedExercise.Code.ToString(), savedExercise.FailureCount, savedExercise.Record));
        await AssertStateIsAsync(gym.Client.Id, wonOutcome);

        // The loser's ID was rolled back with its workout: a resubmit is processed as new, against the winner's state.
        var (lostId, lostSets) = won.WorkoutId == increaseId ? (failureId, FailureSets) : (increaseId, IncreaseSets);
        var resubmit = await SubmitAsync(client, lostId, Today, (Squat, lostSets));
        Assert.Equal(HttpStatusCode.Created, resubmit.StatusCode);
        var resubmitted = await ReadResultAsync(resubmit);
        Assert.Equal(lostId, resubmitted.WorkoutId);
        Assert.Equal(2, await CountWorkoutsAsync(gym.Client.Id));
        await AssertStateIsAsync(gym.Client.Id, Assert.Single(resubmitted.Exercises));
    }

    // --- Scope of the lookup ---

    [Fact]
    public async Task AnotherClientOfTheSameGym_ReusingTheWorkoutId_GetsTheirOwnWorkoutProcessed()
    {
        var (gym, clientY) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await SubmitAsync(clientY, workoutId, Today, (Squat, IncreaseSets))).StatusCode);
        var x = await factory.AddClientAsync(gym);
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await AssignSucceedsAsync(coach, x.Id, await CreateProgramAsync(coach, (Squat, SquatParameters)));
        var clientX = await factory.CreateClientForAsync(x);

        var response = await SubmitAsync(clientX, workoutId, Today, (Squat, FailureSets));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await ReadResultAsync(response);
        Assert.Equal(workoutId, result.WorkoutId);
        Assert.Equal([FailureOutcome], result.Exercises);
        await AssertStateIsAsync(x.Id, FailureOutcome);
        await AssertWorkoutUnchangedAsync(gym.Client.Id, workoutId);
    }

    [Fact]
    public async Task AClientOfAnotherGym_ReusingTheWorkoutId_GetsTheirOwnWorkoutProcessed()
    {
        var (gymB, clientB) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await SubmitAsync(clientB, workoutId, Today, (Squat, IncreaseSets))).StatusCode);
        var (gymA, clientA) = await ClientWithProgramAsync();

        var response = await SubmitAsync(clientA, workoutId, Today, (Squat, FailureSets));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await ReadResultAsync(response);
        Assert.Equal(workoutId, result.WorkoutId);
        Assert.Equal([FailureOutcome], result.Exercises);
        await AssertStateIsAsync(gymA.Client.Id, FailureOutcome);
        await AssertWorkoutUnchangedAsync(gymB.Client.Id, workoutId);
    }

    // --- Helpers ---

    /// <summary>The section 3 squat: 3 × 5–8, Increment 5 kg, starting at 60 kg.</summary>
    private static readonly object SquatParameters = new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m };

    /// <summary>The section 3 bench press: 3 × 6–10, Increment 2,5 kg, starting at 47,5 kg.</summary>
    private static readonly object BenchParameters = new { sets = 3, minReps = 6, maxReps = 10, startingWeight = 47.5m, increment = 2.5m };

    private static DateTimeOffset Today => DateTimeOffset.UtcNow;

    /// <summary>Starts every request together, after all of them are ready, and waits for every response.</summary>
    private static async Task<HttpResponseMessage[]> InParallelAsync(params Func<Task<HttpResponseMessage>>[] requests)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = requests.Select(async send =>
        {
            await start.Task;
            return await send();
        }).ToList();
        start.SetResult();
        return await Task.WhenAll(sent);
    }

    /// <summary>A seeded Gym whose client has the squat and bench program assigned, and that client's HttpClient.</summary>
    private async Task<(SeededGym Gym, HttpClient Client)> ClientWithProgramAsync()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await CreateProgramAsync(coach, (Squat, SquatParameters), (Bench, BenchParameters));
        await AssignSucceedsAsync(coach, gym.Client.Id, programId);
        return (gym, await factory.CreateClientForAsync(gym.Client));
    }

    private static async Task<Guid> CreateProgramAsync(HttpClient coach, params (Guid ExerciseId, object Parameters)[] exercises)
    {
        var response = await coach.PostAsJsonAsync("/programs", new
        {
            name = "Jėga A",
            exercises = exercises.Select(e => new { exerciseId = e.ExerciseId, schemeKey = DoubleProgression, parameters = e.Parameters }),
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedProgram>(Ct))!.Id;
    }

    private static async Task AssignSucceedsAsync(HttpClient coach, Guid clientId, Guid programId) =>
        Assert.Equal(HttpStatusCode.NoContent,
            (await coach.PutAsJsonAsync($"/clients/{clientId}/program", new { programId }, Ct)).StatusCode);

    private static Task<HttpResponseMessage> SubmitAsync(
        HttpClient caller, Guid workoutId, DateTimeOffset date, params (Guid ExerciseId, (decimal Kg, int Reps)[] Sets)[] exercises) =>
        caller.PostAsJsonAsync("/workouts", new
        {
            workoutId,
            date,
            exercises = exercises.Select(e => new
            {
                exerciseId = e.ExerciseId,
                sets = e.Sets.Select(s => new { weight = s.Kg, reps = s.Reps }),
            }),
        }, Ct);

    private static Task<HttpResponseMessage> PostJsonAsync(HttpClient caller, string json) =>
        caller.PostAsync("/workouts", new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static async Task<SubmitResult> ReadResultAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<SubmitResult>(Ct))!;

    /// <summary>Puts a state where earlier workouts would have left it, directly in the database.</summary>
    private async Task SetStateAsync(Guid clientId, Guid exerciseId, decimal target, decimal? record, int failureCount)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var state = await db.ExerciseStates.IgnoreQueryFilters().SingleAsync(s => s.ClientId == clientId && s.ExerciseId == exerciseId, Ct);
        state.Target = target;
        state.Record = record;
        state.SchemeState = $$"""{"failureCount":{{failureCount}}}""";
        await db.SaveChangesAsync(Ct);
    }

    private async Task<ClientExerciseState> StateAsync(Guid clientId, Guid exerciseId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.ExerciseStates.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(s => s.ClientId == clientId && s.ExerciseId == exerciseId, Ct);
    }

    /// <summary>The client's squat state holds the given outcome's Target, Record and Failure counter.</summary>
    private async Task AssertStateIsAsync(Guid clientId, Outcome outcome)
    {
        var state = await StateAsync(clientId, outcome.ExerciseId);
        Assert.Equal((outcome.Target, outcome.Record, outcome.FailureCount), (state.Target, state.Record, FailureCountOf(state)));
    }

    private async Task<List<Workout>> WorkoutsOfAsync(Guid clientId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Workouts.IgnoreQueryFilters().AsNoTracking()
            .Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .Where(w => w.ClientId == clientId)
            .ToListAsync(Ct);
    }

    private async Task<int> CountWorkoutsAsync(Guid clientId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Workouts.IgnoreQueryFilters().CountAsync(w => w.ClientId == clientId, Ct);
    }

    /// <summary>The client's one workout is still the section 3 increase saved under the ID, and their state still 65 kg.</summary>
    private async Task AssertWorkoutUnchangedAsync(Guid clientId, Guid workoutId)
    {
        var saved = Assert.Single(await WorkoutsOfAsync(clientId));
        Assert.Equal(workoutId, saved.ClientWorkoutId);
        var exercise = Assert.Single(saved.Exercises);
        Assert.Equal((Squat, 65m, Plates.Engine.DecisionCode.Increase, 0, (decimal?)76.0m),
            (exercise.ExerciseId, exercise.Target, exercise.Code, exercise.FailureCount, exercise.Record));
        Assert.Equal([(1, 60m, 8), (2, 60m, 8), (3, 60m, 8)], exercise.Sets.OrderBy(s => s.Number).Select(s => (s.Number, s.Weight, s.Reps)));
        await AssertStateIsAsync(clientId, IncreaseOutcome);
    }

    private static int FailureCountOf(ClientExerciseState state)
    {
        using var json = JsonDocument.Parse(state.SchemeState);
        return json.RootElement.GetProperty("failureCount").GetInt32();
    }

    /// <summary>One ProblemDetails with the given status and <c>detail</c>.</summary>
    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(detail, problem!.Detail);
    }

    private sealed record CreatedProgram(Guid Id);

    private sealed record SubmitResult(Guid WorkoutId, Outcome[] Exercises);

    private sealed record Outcome(Guid ExerciseId, decimal Target, string Code, string Reason, int FailureCount, decimal? Record);
}
