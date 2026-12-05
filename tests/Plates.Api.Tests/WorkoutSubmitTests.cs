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
/// <c>POST /workouts</c>: the client submits a whole workout against the active program and gets, for every logged
/// exercise, the next Target, the decision code, the reason, the Failure counter and the Record. Invalid input is
/// rejected with every error and nothing is saved.
/// </summary>
[Collection(ApiCollection.Name)]
public class WorkoutSubmitTests(PlatesApiFactory factory)
{
    private const string DoubleProgression = "double-progression";

    private const string IncreaseReason = "Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.";
    private const string HoldReason = "Ne visose serijose pasiektas maksimumas – svoris nekeičiamas.";
    private const string FailureReason = "Ne visose serijose pasiektas minimumas – svoris nekeičiamas.";
    private const string DeloadReason = "Pasiekta nesėkmių riba – svoris mažinamas.";

    private const string WorkoutIdMissing = "Nenurodytas treniruotės identifikatorius";
    private const string DateMissing = "Nenurodyta treniruotės data";
    private const string NoExercises = "Treniruotėje nėra nė vieno pratimo";
    private const string ExerciseMissing = "Nenurodytas pratimas";
    private const string SetIncomplete = "Serijoje nenurodytas svoris arba pakartojimų skaičius";
    private const string NoActiveProgram = "Jums nepriskirta programa";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;
    private static readonly Guid Deadlift = CatalogueExercises.Deadlift;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- Decisions (section 3) ---

    [Fact]
    public async Task Section3Increase_Returns201_WithTheNextTargetCodeReasonCounterAndRecord()
    {
        var (_, client) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();

        var response = await SubmitAsync(client, workoutId, Today, (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<SubmitResult>(Ct))!;
        Assert.Equal(workoutId, result.WorkoutId);
        Assert.Equal([new Outcome(Squat, 65m, "Increase", IncreaseReason, 0, 76.0m)], result.Exercises);
    }

    [Fact]
    public async Task Section3Increase_TargetsAfterwardsShow65KgAndRecord76()
    {
        var (gym, client) = await ClientWithProgramAsync();

        await SubmitSucceedsAsync(client, (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        var targets = await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct);
        var squat = Assert.Single(targets!, t => t.ExerciseId == Squat);
        Assert.Equal(65m, squat.Target);
        Assert.Equal(76.0m, squat.Record);
        Assert.Equal(0, FailureCountOf(await StateAsync(gym.Client.Id, Squat)));
    }

    [Fact]
    public async Task Hold_KeepsTheTarget_ResetsTheCounter_AndKeepsAHigherRecord()
    {
        var (gym, client) = await ClientWithProgramAsync();
        await SetStateAsync(gym.Client.Id, Squat, target: 60m, record: 80m, failureCount: 1);

        var result = await SubmitSucceedsAsync(client, (Squat, [(60m, 8), (60m, 7), (60m, 6)]));

        Assert.Equal([new Outcome(Squat, 60m, "Hold", HoldReason, 0, 80m)], result.Exercises);
        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((60m, (decimal?)80m, 0), (state.Target, state.Record, FailureCountOf(state)));
    }

    [Fact]
    public async Task Failure_KeepsTheTarget_AndStoresCounter1AndTheRecord()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var result = await SubmitSucceedsAsync(client, (Squat, [(60m, 7), (60m, 6), (60m, 4)]));

        Assert.Equal([new Outcome(Squat, 60m, "Failure", FailureReason, 1, 74.0m)], result.Exercises);
        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((60m, (decimal?)74.0m, 1), (state.Target, state.Record, FailureCountOf(state)));
    }

    [Fact]
    public async Task ASecondFailure_ReadsTheStoredCounter_AndDeloadsTo52_5Kg()
    {
        var (gym, client) = await ClientWithProgramAsync();
        await SubmitSucceedsAsync(client, (Squat, [(60m, 7), (60m, 6), (60m, 4)]));

        var result = await SubmitSucceedsAsync(client, (Squat, [(60m, 7), (60m, 6), (60m, 4)]));

        // 60 kg − 10 % = 54 kg, rounded down to the 2,5 kg plate step.
        Assert.Equal([new Outcome(Squat, 52.5m, "Deload", DeloadReason, 0, 74.0m)], result.Exercises);
        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((52.5m, (decimal?)74.0m, 0), (state.Target, state.Record, FailureCountOf(state)));
    }

    [Fact]
    public async Task TheResponseListsTheLoggedExercisesInRequestOrder()
    {
        var (_, client) = await ClientWithProgramAsync();

        var result = await SubmitSucceedsAsync(client,
            (Bench, [(47.5m, 10), (47.5m, 10), (47.5m, 10)]),
            (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        Assert.Equal([Bench, Squat], result.Exercises.Select(e => e.ExerciseId));
    }

    // --- Storage ---

    [Fact]
    public async Task TheWorkoutIsStored_WithTheClientIdTheDateTheSetsAndTheOutcome_InTheCallersGym()
    {
        var (gym, client) = await ClientWithProgramAsync();
        var workoutId = Guid.NewGuid();
        using var _ = factory.Clock.Freeze(out var now);
        var date = now.ToOffset(TimeSpan.FromHours(14));

        Assert.Equal(HttpStatusCode.Created,
            (await SubmitAsync(client, workoutId, date, (Squat, [(60m, 8), (60m, 8), (62.5m, 8)]))).StatusCode);

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var workout = await db.Workouts.IgnoreQueryFilters().AsNoTracking()
            .Include(w => w.Exercises).ThenInclude(e => e.Sets)
            .SingleAsync(w => w.ClientId == gym.Client.Id, Ct);
        Assert.Equal(gym.Id, workout.TenantId);
        Assert.Equal(workoutId, workout.ClientWorkoutId);
        Assert.NotEqual(workoutId, workout.Id);
        // The calendar date in the client's own offset (+14:00), as the engine checked it.
        Assert.Equal(DateOnly.FromDateTime(date.DateTime), workout.Date);
        Assert.Equal(now, workout.SubmittedAt);

        var exercise = Assert.Single(workout.Exercises);
        Assert.Equal(
            (gym.Id, 0, Squat, 65m, Plates.Engine.DecisionCode.Increase, 0, (decimal?)79.2m),
            (exercise.TenantId, exercise.Position, exercise.ExerciseId, exercise.Target, exercise.Code, exercise.FailureCount, exercise.Record));
        Assert.Equal(
            [(gym.Id, 1, 60m, 8), (gym.Id, 2, 60m, 8), (gym.Id, 3, 62.5m, 8)],
            exercise.Sets.OrderBy(s => s.Number).Select(s => (s.TenantId, s.Number, s.Weight, s.Reps)));
    }

    // --- Skipped exercises (clarified rule 9) ---

    [Fact]
    public async Task ASkippedExercise_IsLeftOutOfTheResponseAndTheWorkout_AndKeepsItsTargetCounterAndRecord()
    {
        var (gym, client) = await ClientWithProgramAsync();
        await SetStateAsync(gym.Client.Id, Bench, target: 47.5m, record: 58.6m, failureCount: 1);

        var result = await SubmitSucceedsAsync(client, (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        Assert.Equal([Squat], result.Exercises.Select(e => e.ExerciseId));
        var bench = await StateAsync(gym.Client.Id, Bench);
        Assert.Equal((47.5m, (decimal?)58.6m, 1), (bench.Target, bench.Record, FailureCountOf(bench)));
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        Assert.Equal([Squat], await db.WorkoutExercises.IgnoreQueryFilters()
            .Where(e => db.Workouts.IgnoreQueryFilters().Any(w => w.Id == e.WorkoutId && w.ClientId == gym.Client.Id))
            .Select(e => e.ExerciseId).ToListAsync(Ct));
    }

    // --- Rule 1 errors ---

    [Fact]
    public async Task Section3ErrorCase_A1000KgSet_Returns400_AndNothingChanges()
    {
        var (gym, client) = await ClientWithProgramAsync();
        await SetStateAsync(gym.Client.Id, Squat, target: 60m, record: 74m, failureCount: 1);

        var response = await SubmitAsync(client, (Squat, [(60m, 8), (1000m, 8), (60m, 8)]));

        await AssertErrorsAsync(response, new ErrorItem(Squat, 2, "2-osios serijos svoris 1000 kg viršija 500 kg ribą"));
        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((60m, (decimal?)74m, 1), (state.Target, state.Record, FailureCountOf(state)));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
        var squat = Assert.Single((await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!, t => t.ExerciseId == Squat);
        Assert.Equal((60m, (decimal?)74m), (squat.Target, squat.Record));
    }

    [Fact]
    public async Task SeveralErrors_AreAllReturned_EachWithItsExerciseAndSetNumber()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await SubmitAsync(client,
            (Squat, [(60m, 51), (60m, 8)]),
            (Bench, [(47.5m, 8), (47.5m, 8), (47.3m, 8), (47.5m, 8)]));

        await AssertErrorsAsync(response,
            new ErrorItem(Squat, 1, "1-osios serijos pakartojimų skaičius 51 turi būti nuo 1 iki 50"),
            new ErrorItem(Bench, 3, "3-iosios serijos svoris 47,3 kg turi būti nurodytas 0,5 kg tikslumu"),
            new ErrorItem(Bench, null, "Pratime atlikta 4 serijos, programoje numatytos 3"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task MoreSetsThanPlanned_Returns400()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await SubmitAsync(client, (Squat, [(60m, 8), (60m, 8), (60m, 8), (60m, 8)]));

        await AssertErrorsAsync(response, new ErrorItem(Squat, null, "Pratime atlikta 4 serijos, programoje numatytos 3"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task AnExerciseEntryWithZeroSets_Returns400()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await SubmitAsync(client, (Squat, []));

        await AssertErrorsAsync(response, new ErrorItem(Squat, null, "Pratime neatlikta nė viena serija"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task AnExerciseEntryWithNullSets_CountsAsZeroSets()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await PostJsonAsync(client,
            $$"""{"workoutId":"{{Guid.NewGuid()}}","date":"{{Today:O}}","exercises":[{"exerciseId":"{{Squat}}","sets":null}]}""");

        await AssertErrorsAsync(response, new ErrorItem(Squat, null, "Pratime neatlikta nė viena serija"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    // --- Negative weight (decision A) ---

    [Fact]
    public async Task ANegativeWeight_Returns400_WithItsExerciseAndSetNumber()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await SubmitAsync(client, (Squat, [(60m, 8), (-5m, 8), (60m, 8)]));

        await AssertErrorsAsync(response, new ErrorItem(Squat, 2, "2-osios serijos svoris -5 kg negali būti neigiamas"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task TwoNegativeSetsInDifferentExercises_AreBothReturned()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await SubmitAsync(client,
            (Squat, [(-5m, 8), (60m, 8), (60m, 8)]),
            (Bench, [(47.5m, 8), (47.5m, 8), (-2.5m, 8)]));

        await AssertErrorsAsync(response,
            new ErrorItem(Squat, 1, "1-osios serijos svoris -5 kg negali būti neigiamas"),
            new ErrorItem(Bench, 3, "3-iosios serijos svoris -2,5 kg negali būti neigiamas"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task NegativeWeights_AreReportedAlone_WithoutTheOtherRule1Errors()
    {
        var (gym, client) = await ClientWithProgramAsync();
        using var _ = factory.Clock.Freeze(out var now);

        // A future date, a 1000 kg set and an exercise not in the program would each be a rule 1 error.
        var response = await SubmitAsync(client, Guid.NewGuid(), now.AddDays(2),
            (Squat, [(1000m, 8), (-5m, 8)]),
            (Deadlift, [(100m, 5)]));

        await AssertErrorsAsync(response, new ErrorItem(Squat, 2, "2-osios serijos svoris -5 kg negali būti neigiamas"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    // --- The active program ---

    [Fact]
    public async Task AnExerciseNotInTheActiveProgram_Returns400()
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await SubmitAsync(client, (Deadlift, [(100m, 5)]));

        await AssertErrorsAsync(response, new ErrorItem(Deadlift, null, "Pratimo nėra programoje"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task AnExerciseOfAReplacedProgram_CountsAsNotInTheProgram_AndItsStateStays()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var oldProgramId = await CreateProgramAsync(coach, (Squat, SquatParameters), (Bench, BenchParameters));
        var newProgramId = await CreateProgramAsync(coach, (Squat, SquatParameters), (Deadlift, StartingAt(100m)));
        await AssignSucceedsAsync(coach, gym.Client.Id, oldProgramId);
        await SetStateAsync(gym.Client.Id, Bench, target: 50m, record: 60m, failureCount: 1);
        await AssignSucceedsAsync(coach, gym.Client.Id, newProgramId);
        var client = await factory.CreateClientForAsync(gym.Client);

        var response = await SubmitAsync(client, (Bench, [(50m, 10), (50m, 10), (50m, 10)]));

        await AssertErrorsAsync(response, new ErrorItem(Bench, null, "Pratimo nėra programoje"));
        var bench = await StateAsync(gym.Client.Id, Bench);
        Assert.Equal((50m, (decimal?)60m, 1), (bench.Target, bench.Record, FailureCountOf(bench)));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task AClientWithNoActiveProgram_Returns400_AndNothingIsSaved()
    {
        var gym = await factory.SeedGymAsync();
        var client = await factory.CreateClientForAsync(gym.Client);

        var response = await SubmitAsync(client, (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        await AssertProblemAsync(response, NoActiveProgram);
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task NoActiveProgram_IsCheckedBeforeNegativeWeights()
    {
        var gym = await factory.SeedGymAsync();
        var client = await factory.CreateClientForAsync(gym.Client);

        var response = await SubmitAsync(client, (Squat, [(-5m, 8)]));

        await AssertProblemAsync(response, NoActiveProgram);
    }

    // --- The date (clarified rule 5: the injected TimeProvider) ---

    [Fact]
    public async Task ADateInTheFuture_Returns400()
    {
        var (gym, client) = await ClientWithProgramAsync();
        using var _ = factory.Clock.Freeze(out var now);

        var response = await SubmitAsync(client, Guid.NewGuid(), now.AddDays(1), (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        await AssertErrorsAsync(response, new ErrorItem(null, null, "Treniruotės data negali būti ateityje"));
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(14)]
    [InlineData(-12)]
    public async Task Today_InTheClientsOwnOffset_IsAccepted(int offsetHours)
    {
        var (gym, client) = await ClientWithProgramAsync();
        using var _ = factory.Clock.Freeze(out var now);
        var date = now.ToOffset(TimeSpan.FromHours(offsetHours));

        var response = await SubmitAsync(client, Guid.NewGuid(), date, (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, await CountWorkoutsAsync(gym.Client.Id));
    }

    // --- Request shape ---

    [Theory]
    [InlineData("""{"date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":8}]}]}""", WorkoutIdMissing)]
    [InlineData("""{"workoutId":null,"date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":8}]}]}""", WorkoutIdMissing)]
    [InlineData("""{"workoutId":"00000000-0000-0000-0000-000000000000","date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":8}]}]}""", WorkoutIdMissing)]
    [InlineData("""{"workoutId":"{id}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":8}]}]}""", DateMissing)]
    [InlineData("""{"workoutId":"{id}","date":null,"exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":8}]}]}""", DateMissing)]
    [InlineData("""{"workoutId":"{id}","date":"{date}"}""", NoExercises)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":null}""", NoExercises)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[]}""", NoExercises)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"sets":[{"weight":60,"reps":8}]}]}""", ExerciseMissing)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"exerciseId":null,"sets":[{"weight":60,"reps":8}]}]}""", ExerciseMissing)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"exerciseId":"00000000-0000-0000-0000-000000000000","sets":[{"weight":60,"reps":8}]}]}""", ExerciseMissing)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[null]}""", ExerciseMissing)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":8},{"reps":8}]}]}""", SetIncomplete)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60}]}]}""", SetIncomplete)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":null,"reps":8}]}]}""", SetIncomplete)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":null}]}]}""", SetIncomplete)]
    [InlineData("""{"workoutId":"{id}","date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[null]}]}""", SetIncomplete)]
    public async Task AnIncompleteRequest_Returns400WithOneDetail_AndNothingIsSaved(string template, string detail)
    {
        var (gym, client) = await ClientWithProgramAsync();

        var response = await PostJsonAsync(client, Fill(template));

        await AssertProblemAsync(response, detail);
        Assert.Equal(0, await CountWorkoutsAsync(gym.Client.Id));
        var squat = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((60m, (decimal?)null, 0), (squat.Target, squat.Record, FailureCountOf(squat)));
    }

    [Fact]
    public async Task TheRequestShape_IsCheckedBeforeTheActiveProgram()
    {
        var gym = await factory.SeedGymAsync();
        var client = await factory.CreateClientForAsync(gym.Client);

        var response = await PostJsonAsync(client,
            Fill("""{"date":"{date}","exercises":[{"exerciseId":"{squat}","sets":[{"weight":60,"reps":8}]}]}"""));

        await AssertProblemAsync(response, WorkoutIdMissing);
    }

    // --- Access ---

    [Theory]
    [InlineData(Roles.Coach)]
    [InlineData(Roles.Owner)]
    public async Task AUserWithoutTheClientRole_Gets403(string role)
    {
        var gym = await factory.SeedGymAsync();
        var caller = await factory.CreateClientForAsync(gym.UserInRole(role));

        var response = await SubmitAsync(caller, (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task NoToken_Gets401()
    {
        var response = await SubmitAsync(factory.CreateClient(), (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- Isolation ---

    [Fact]
    public async Task GymIsolation_AnotherGymsStateOfTheSameExercise_IsNeitherReadNorChanged()
    {
        var (_, clientA) = await ClientWithProgramAsync();
        var (gymB, _) = await ClientWithProgramAsync();
        await SetStateAsync(gymB.Client.Id, Squat, target: 100m, record: 120m, failureCount: 1);

        var result = await SubmitSucceedsAsync(clientA, (Squat, [(60m, 7), (60m, 6), (60m, 4)]));

        // Gym A's own state (counter 0) decides: a first Failure, not gym B's second one (Deload).
        Assert.Equal([new Outcome(Squat, 60m, "Failure", FailureReason, 1, 74.0m)], result.Exercises);
        var stateB = await StateAsync(gymB.Client.Id, Squat);
        Assert.Equal((100m, (decimal?)120m, 1), (stateB.Target, stateB.Record, FailureCountOf(stateB)));
        Assert.Equal(0, await CountWorkoutsAsync(gymB.Client.Id));
    }

    [Fact]
    public async Task AnotherClientOfTheSameGym_KeepsTheirState()
    {
        var (gym, client) = await ClientWithProgramAsync();
        var other = await factory.AddClientAsync(gym);
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await AssignSucceedsAsync(coach, other.Id, await CreateProgramAsync(coach, (Squat, SquatParameters)));
        await SetStateAsync(other.Id, Squat, target: 70m, record: 90m, failureCount: 1);

        await SubmitSucceedsAsync(client, (Squat, [(60m, 8), (60m, 8), (60m, 8)]));

        var state = await StateAsync(other.Id, Squat);
        Assert.Equal((70m, (decimal?)90m, 1), (state.Target, state.Record, FailureCountOf(state)));
        Assert.Equal(0, await CountWorkoutsAsync(other.Id));
    }

    // --- Helpers ---

    /// <summary>The section 3 squat: 3 × 5–8, Increment 5 kg, starting at 60 kg.</summary>
    private static readonly object SquatParameters = new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m };

    /// <summary>The section 3 bench press: 3 × 6–10, Increment 2,5 kg, starting at 47,5 kg.</summary>
    private static readonly object BenchParameters = new { sets = 3, minReps = 6, maxReps = 10, startingWeight = 47.5m, increment = 2.5m };

    /// <summary>Today by the real clock; tests that need an exact "now" freeze the test clock.</summary>
    private static DateTimeOffset Today => DateTimeOffset.UtcNow;

    private static object StartingAt(decimal startingWeight) =>
        new { sets = 3, minReps = 5, maxReps = 8, startingWeight, increment = 5m };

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

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient caller, params (Guid ExerciseId, (decimal Kg, int Reps)[] Sets)[] exercises) =>
        SubmitAsync(caller, Guid.NewGuid(), Today, exercises);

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

    private static async Task<SubmitResult> SubmitSucceedsAsync(HttpClient client, params (Guid ExerciseId, (decimal Kg, int Reps)[] Sets)[] exercises)
    {
        var response = await SubmitAsync(client, exercises);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SubmitResult>(Ct))!;
    }

    private static Task<HttpResponseMessage> PostJsonAsync(HttpClient caller, string json) =>
        caller.PostAsync("/workouts", new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static string Fill(string template) => template
        .Replace("{id}", Guid.NewGuid().ToString())
        .Replace("{date}", Today.ToString("O"))
        .Replace("{squat}", Squat.ToString());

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

    private async Task<int> CountWorkoutsAsync(Guid clientId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Workouts.IgnoreQueryFilters().CountAsync(w => w.ClientId == clientId, Ct);
    }

    private static int FailureCountOf(ClientExerciseState state)
    {
        using var json = JsonDocument.Parse(state.SchemeState);
        return json.RootElement.GetProperty("failureCount").GetInt32();
    }

    /// <summary>One 400 ProblemDetails whose <c>errors</c> list is exactly the given errors, in order.</summary>
    private static async Task AssertErrorsAsync(HttpResponseMessage response, params ErrorItem[] expected)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var errors = body.RootElement.GetProperty("errors").Deserialize<ErrorItem[]>(JsonSerializerOptions.Web);
        Assert.Equal(expected, errors);
    }

    /// <summary>One 400 ProblemDetails with the given <c>detail</c>.</summary>
    private static async Task AssertProblemAsync(HttpResponseMessage response, string detail)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(detail, problem!.Detail);
    }

    private sealed record CreatedProgram(Guid Id);

    private sealed record SubmitResult(Guid WorkoutId, Outcome[] Exercises);

    private sealed record Outcome(Guid ExerciseId, decimal Target, string Code, string Reason, int FailureCount, decimal? Record);

    private sealed record ErrorItem(Guid? ExerciseId, int? SetNumber, string Message);

    private sealed record TargetItem(Guid ExerciseId, decimal Target, decimal? Record);
}
