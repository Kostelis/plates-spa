using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>
/// <c>PUT /programs/{programId}</c>: the coach who created a program edits its name, parameters and exercises. Kept
/// exercises keep every client's state; an added exercise starts for every client on the program; a removed one leaves
/// its states as they are (account decision 4).
/// </summary>
[Collection(ApiCollection.Name)]
public class ProgramEditTests(PlatesApiFactory factory)
{
    private const string DoubleProgression = "double-progression";
    private const string ProgramNotFound = "Programa nerasta";
    private const string IncreaseReason = "Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;
    private static readonly Guid Deadlift = CatalogueExercises.Deadlift;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- Edit and answer ---

    [Fact]
    public async Task Edit_Returns200WithTheProgram_NameOrderAndParametersAsSent_AndListShowsIt()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var created = await CreateAsync(coach, "Jėga A", Entry(Squat, StartingAt(60m)), Entry(Bench, StartingAt(47.5m)));
        // The stored CreatedAt (microseconds), not the create response's in-memory value.
        var storedCreatedAt = Assert.Single((await coach.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!).CreatedAt;

        var response = await EditAsync(coach, created.Id, "  Jėga B  ",
            Entry(Deadlift, new { sets = 4, minReps = 3, maxReps = 6, startingWeight = 100m, increment = 5m, deloadPercentage = 0.15m, failureLimit = 3 }),
            Entry(Squat, new { sets = 3, minReps = 6, maxReps = 10, startingWeight = 60m, increment = 2.5m }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var edited = (await response.Content.ReadFromJsonAsync<ProgramItem>(Ct))!;
        Assert.Equal(created.Id, edited.Id);
        Assert.Equal("Jėga B", edited.Name);
        Assert.Equal(storedCreatedAt, edited.CreatedAt);
        Assert.Equal(
            [
                new ProgramExerciseItem(Deadlift, "Mirties trauka", DoubleProgression, new Parameters(4, 3, 6, 100m, 5m, 0.15m, 3)),
                new ProgramExerciseItem(Squat, "Pritūpimas", DoubleProgression, new Parameters(3, 6, 10, 60m, 2.5m, 0.1m, 2)),
            ],
            edited.Exercises);

        var listed = Assert.Single((await coach.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!);
        Assert.Equal(edited.Name, listed.Name);
        Assert.Equal(edited.Exercises, listed.Exercises);
    }

    // --- Kept exercises ---

    [Fact]
    public async Task ChangedParameters_KeepEachClientsTargetFailureCounterAndRecord()
    {
        var (gym, coach, programId) = await ProgramAssignedToClientAsync((Squat, StartingAt(60m)));
        await SetStateAsync(gym.Client.Id, Squat, target: 70m, record: 85.3m, failureCount: 1);

        await EditSucceedsAsync(coach, programId, Entry(Squat, new { sets = 4, minReps = 6, maxReps = 10, startingWeight = 80m, increment = 2.5m }));

        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal((70m, (decimal?)85.3m, 1), (state.Target, state.Record, FailureCountOf(state)));
        var squat = Assert.Single(await TargetsOfAsync(gym.Client));
        Assert.Equal((4, 70m, (decimal?)85.3m), (squat.Sets, squat.Target, squat.Record));
    }

    [Fact]
    public async Task ChangedParameters_TheNextWorkoutIsDecidedWithTheNewOnes()
    {
        var (gym, coach, programId) = await ProgramAssignedToClientAsync((Squat, StartingAt(60m)));

        // Under the old 5–8 reps, 6 reps in every set holds the weight; under the new 4–6 it is the maximum.
        await EditSucceedsAsync(coach, programId, Entry(Squat, new { sets = 3, minReps = 4, maxReps = 6, startingWeight = 60m, increment = 2.5m }));
        var client = await factory.CreateClientForAsync(gym.Client);
        var response = await client.PostWorkoutAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, (Squat, ProgressTestApi.Sets(60m, 6, 6, 6)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var outcome = Assert.Single((await response.Content.ReadFromJsonAsync<WorkoutItem>(Ct))!.Exercises);
        Assert.Equal((62.5m, "Increase", IncreaseReason), (outcome.Target, outcome.Code, outcome.Reason));
    }

    // --- Added exercises ---

    [Fact]
    public async Task AnAddedExercise_AppearsInTargetsAtItsStartingWeightWithNoRecord_ForEveryClientOnTheProgram()
    {
        var (gym, coach, programId) = await ProgramAssignedToClientAsync((Squat, StartingAt(60m)));
        var secondClient = await factory.AddClientAsync(gym);
        await coach.AssignAsync(secondClient.Id, programId);

        await EditSucceedsAsync(coach, programId, Entry(Squat, StartingAt(60m)), Entry(Bench, StartingAt(47.5m)));

        foreach (var client in new[] { gym.Client, secondClient })
        {
            var targets = await TargetsOfAsync(client);
            Assert.Equal([Squat, Bench], targets.Select(t => t.ExerciseId));
            Assert.Equal((47.5m, (decimal?)null), (targets[1].Target, targets[1].Record));
            var bench = await StateAsync(client.Id, Bench);
            Assert.Equal(gym.Id, bench.TenantId);
            Assert.Equal(0, FailureCountOf(bench));
        }
    }

    [Fact]
    public async Task AnAddedExercise_IsAcceptedByTheWorkoutEndpoint()
    {
        var (gym, coach, programId) = await ProgramAssignedToClientAsync((Squat, StartingAt(60m)));

        await EditSucceedsAsync(coach, programId, Entry(Squat, StartingAt(60m)), Entry(Bench, StartingAt(47.5m)));
        var client = await factory.CreateClientForAsync(gym.Client);
        var response = await client.PostWorkoutAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, (Bench, ProgressTestApi.Sets(47.5m, 8, 8, 8)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var outcome = Assert.Single((await response.Content.ReadFromJsonAsync<WorkoutItem>(Ct))!.Exercises);
        Assert.Equal((Bench, 52.5m, "Increase"), (outcome.ExerciseId, outcome.Target, outcome.Code));
    }

    [Fact]
    public async Task AnAddedExerciseWithAnOlderState_StartsAgain_AndKeepsTheRecord()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var oldProgramId = await coach.CreateProgramAsync((Squat, StartingAt(60m)), (Deadlift, StartingAt(100m)));
        await coach.AssignAsync(gym.Client.Id, oldProgramId);
        await SetStateAsync(gym.Client.Id, Deadlift, target: 120m, record: 140.5m, failureCount: 1);
        var programId = await coach.CreateProgramAsync((Squat, StartingAt(60m)));
        await coach.AssignAsync(gym.Client.Id, programId);

        await EditSucceedsAsync(coach, programId, Entry(Squat, StartingAt(60m)), Entry(Deadlift, StartingAt(110m)));

        var deadlift = await StateAsync(gym.Client.Id, Deadlift);
        Assert.Equal((110m, (decimal?)140.5m, 0), (deadlift.Target, deadlift.Record, FailureCountOf(deadlift)));
        Assert.Equal(1, await CountStatesAsync(gym.Client.Id, Deadlift));
    }

    [Fact]
    public async Task AnAddedExercise_GivesNoStateToAClientWhoseActiveProgramIsAnotherOne()
    {
        var (gym, coach, programId) = await ProgramAssignedToClientAsync((Squat, StartingAt(60m)));
        var otherClient = await factory.AddClientAsync(gym);
        var otherProgramId = await coach.CreateProgramAsync((Squat, StartingAt(80m)));
        await coach.AssignAsync(otherClient.Id, programId);
        await coach.AssignAsync(otherClient.Id, otherProgramId);

        await EditSucceedsAsync(coach, programId, Entry(Squat, StartingAt(60m)), Entry(Bench, StartingAt(47.5m)));

        Assert.Equal(0, await CountStatesAsync(otherClient.Id, Bench));
        Assert.Equal([Squat], (await TargetsOfAsync(otherClient)).Select(t => t.ExerciseId));
    }

    // --- Removed exercises ---

    [Fact]
    public async Task ARemovedExercise_LeavesTargets_AndItsStateRowStaysUnchanged()
    {
        var (gym, coach, programId) = await ProgramAssignedToClientAsync((Squat, StartingAt(60m)), (Bench, StartingAt(47.5m)));
        await SetStateAsync(gym.Client.Id, Bench, target: 50m, record: 60.2m, failureCount: 1);
        var before = await StateAsync(gym.Client.Id, Bench);

        await EditSucceedsAsync(coach, programId, Entry(Squat, StartingAt(60m)));

        Assert.Equal([Squat], (await TargetsOfAsync(gym.Client)).Select(t => t.ExerciseId));
        var after = await StateAsync(gym.Client.Id, Bench);
        Assert.Equal(
            (before.Id, before.Target, before.Record, before.SchemeState, before.Version),
            (after.Id, after.Target, after.Record, after.SchemeState, after.Version));
    }

    // --- Invalid requests ---

    [Fact]
    public async Task Edit_WithErrors_Returns400_WithEveryErrorAtOnce_AndChangesNothing()
    {
        var (gym, coach, programId) = await ProgramAssignedToClientAsync((Squat, StartingAt(60m)));
        var before = await StoredProgramAsync(programId);
        var unknown = Guid.NewGuid();

        var response = await EditAsync(coach, programId, "   ",
            Entry(Squat, new { sets = 0, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m }),
            Entry(unknown, StartingAt(60m)),
            Entry(Squat, StartingAt(60m)),
            Entry(Bench, new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60.3m, increment = 5m }));

        Assert.Equal(
            [
                new Error(null, null, "Programos pavadinimas negali būti tuščias"),
                new Error(0, Squat, "Serijų skaičius turi būti bent 1"),
                new Error(1, unknown, "Pratimo nėra kataloge"),
                new Error(2, Squat, "Pratimas programoje nurodytas kelis kartus"),
                new Error(3, Bench, "Pradinis svoris 60,3 kg turi būti nurodytas 0,5 kg tikslumu"),
            ],
            await ErrorsOfAsync(response));
        Assert.Equal(before, await StoredProgramAsync(programId));
        Assert.Equal(0, await CountStatesAsync(gym.Client.Id, Bench));
    }

    [Fact]
    public async Task Edit_WithAnEmptyExerciseList_Returns400()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramAsync((Squat, StartingAt(60m)));

        var response = await EditAsync(coach, programId, "Jėga A");

        Assert.Equal([new Error(null, null, "Programoje turi būti bent vienas pratimas")], await ErrorsOfAsync(response));
    }

    // --- Missing and foreign ---

    [Fact]
    public async Task Edit_AnotherCoachsProgramInTheSameGym_Returns404_AndChangesNothing()
    {
        var gym = await factory.SeedGymAsync();
        var otherCoach = await factory.CreateClientForAsync(await factory.AddCoachAsync(gym));
        var programId = await otherCoach.CreateProgramAsync((Squat, StartingAt(60m)));
        var before = await StoredProgramAsync(programId);

        var response = await EditAsync(await factory.CreateClientForAsync(gym.Coach), programId, "Jėga B", Entry(Bench, StartingAt(47.5m)));

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ProgramNotFound);
        Assert.Equal(before, await StoredProgramAsync(programId));
    }

    [Fact]
    public async Task Edit_AMissingProgram_Returns404()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await EditAsync(coach, Guid.NewGuid(), "Jėga B", Entry(Squat, StartingAt(60m)));

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ProgramNotFound);
    }

    [Fact]
    public async Task Edit_AMissingProgramWithAnInvalidBody_Returns404_TheProgramIsLookedUpFirst()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await EditAsync(coach, Guid.NewGuid(), "   ");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ProgramNotFound);
    }

    // --- Gym isolation ---

    [Fact]
    public async Task Edit_AnotherGymsProgram_GetsTheSameResponseAsAMissingOne_AndChangesNothingInEitherGym()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var coachA = await factory.CreateClientForAsync(gymA.Coach);
        var coachB = await factory.CreateClientForAsync(gymB.Coach);
        var programA = await coachA.CreateProgramAsync((Squat, StartingAt(60m)));
        await coachA.AssignAsync(gymA.Client.Id, programA);
        var before = await StoredProgramAsync(programA);

        var foreign = await EditAsync(coachB, programA, "Jėga B", Entry(Squat, StartingAt(80m)), Entry(Bench, StartingAt(47.5m)));
        var missing = await EditAsync(coachB, Guid.NewGuid(), "Jėga B", Entry(Squat, StartingAt(80m)), Entry(Bench, StartingAt(47.5m)));

        var foreignProblem = await AssertProblemAsync(foreign, HttpStatusCode.NotFound, ProgramNotFound);
        var missingProblem = await AssertProblemAsync(missing, HttpStatusCode.NotFound, ProgramNotFound);
        Assert.Equal((missingProblem.Title, missingProblem.Detail), (foreignProblem.Title, foreignProblem.Detail));
        Assert.Equal(before, await StoredProgramAsync(programA));
        Assert.Equal(0, await CountStatesAsync(gymA.Client.Id, Bench));
        Assert.Equal(0, await CountProgramsAsync(gymB.Id));
        Assert.Equal(0, await CountGymStatesAsync(gymB.Id));
    }

    // --- Who may edit ---

    [Fact]
    public async Task Edit_ByAnOwnerWhoIsAlsoCoach_OwnProgram_Returns200()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddRoleAsync(gym.Owner, Roles.Coach);
        var owner = await factory.CreateClientForAsync(gym.Owner);
        var programId = await owner.CreateProgramAsync((Squat, StartingAt(60m)));

        var response = await EditAsync(owner, programId, "Jėga B", Entry(Squat, StartingAt(60m)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("client")]
    [InlineData("platform-admin")]
    public async Task Edit_ByOwnerWithoutCoachRoleClientOrAdmin_Returns403_AndChangesNothing(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var programId = await (await factory.CreateClientForAsync(gym.Coach)).CreateProgramAsync((Squat, StartingAt(60m)));
        var before = await StoredProgramAsync(programId);
        var caller = callerRole == Roles.PlatformAdmin
            ? await factory.CreateClientForAdminAsync()
            : await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await EditAsync(caller, programId, "Jėga B", Entry(Bench, StartingAt(47.5m)));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(before, await StoredProgramAsync(programId));
    }

    [Fact]
    public async Task Edit_WithoutToken_Returns401()
    {
        var response = await EditAsync(factory.CreateClient(), Guid.NewGuid(), "Jėga B", Entry(Squat, StartingAt(60m)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- Helpers ---

    private static object StartingAt(decimal startingWeight) => ProgressTestApi.StartingAt(startingWeight);

    private static object Entry(Guid exerciseId, object parameters) => new { exerciseId, schemeKey = DoubleProgression, parameters };

    /// <summary>A Gym whose client has a new program of the Gym's coach assigned.</summary>
    private async Task<(SeededGym Gym, HttpClient Coach, Guid ProgramId)> ProgramAssignedToClientAsync(
        params (Guid ExerciseId, object Parameters)[] exercises)
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramAsync(exercises);
        await coach.AssignAsync(gym.Client.Id, programId);
        return (gym, coach, programId);
    }

    private static async Task<ProgramItem> CreateAsync(HttpClient coach, string name, params object[] exercises)
    {
        var response = await coach.PostAsJsonAsync("/programs", new { name, exercises }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProgramItem>(Ct))!;
    }

    private static Task<HttpResponseMessage> EditAsync(HttpClient caller, Guid programId, string name, params object[] exercises) =>
        caller.PutAsJsonAsync($"/programs/{programId}", new { name, exercises }, Ct);

    private static async Task EditSucceedsAsync(HttpClient coach, Guid programId, params object[] exercises) =>
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(coach, programId, ProgressTestApi.ProgramName, exercises)).StatusCode);

    private async Task<TargetItem[]> TargetsOfAsync(SeededUser client)
    {
        var http = await factory.CreateClientForAsync(client);
        return (await http.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
    }

    /// <summary>The stored program as one comparable text: its name and every exercise row in position order.</summary>
    private async Task<string> StoredProgramAsync(Guid programId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var program = await db.Programs.IgnoreQueryFilters().AsNoTracking().SingleAsync(p => p.Id == programId, Ct);
        var exercises = await db.ProgramExercises.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.ProgramId == programId).OrderBy(e => e.Position)
            .ToListAsync(Ct);
        return string.Join("\n",
            [program.Name, .. exercises.Select(e => $"{e.Id} {e.Position} {e.ExerciseId} {e.SchemeKey} {e.Parameters}")]);
    }

    /// <summary>Puts a state where a few workouts would have left it, directly in the database.</summary>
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

    private async Task<int> CountStatesAsync(Guid clientId, Guid exerciseId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.ExerciseStates.IgnoreQueryFilters().CountAsync(s => s.ClientId == clientId && s.ExerciseId == exerciseId, Ct);
    }

    private async Task<int> CountGymStatesAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.ExerciseStates.IgnoreQueryFilters().CountAsync(s => s.TenantId == gymId, Ct);
    }

    private async Task<int> CountProgramsAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Programs.IgnoreQueryFilters().CountAsync(p => p.TenantId == gymId, Ct);
    }

    private static int FailureCountOf(ClientExerciseState state)
    {
        using var json = JsonDocument.Parse(state.SchemeState);
        return json.RootElement.GetProperty("failureCount").GetInt32();
    }

    private static async Task<Error[]> ErrorsOfAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<ProblemWithErrors>(Ct))!.Errors;
    }

    private static async Task<ProblemDetails> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!;
        Assert.Equal(detail, problem.Detail);
        return problem;
    }

    private sealed record ProgramItem(Guid Id, string Name, DateTimeOffset CreatedAt, ProgramExerciseItem[] Exercises);

    private sealed record ProgramExerciseItem(Guid ExerciseId, string ExerciseName, string SchemeKey, Parameters Parameters);

    private sealed record Parameters(
        int Sets, int MinReps, int MaxReps, decimal StartingWeight, decimal Increment, decimal DeloadPercentage, int FailureLimit);

    private sealed record Error(int? ExerciseIndex, Guid? ExerciseId, string Message);

    private sealed record ProblemWithErrors(int Status, Error[] Errors);
}
