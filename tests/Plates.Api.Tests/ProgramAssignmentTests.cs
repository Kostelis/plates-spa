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
/// <c>PUT /clients/{clientId}/program</c> and <c>GET /me/targets</c>: a coach assigns an own program to an own client;
/// the client sees the current Target and Record of every exercise of the active program.
/// </summary>
[Collection(ApiCollection.Name)]
public class ProgramAssignmentTests(PlatesApiFactory factory)
{
    private const string DoubleProgression = "double-progression";
    private const string ClientNotFound = "Klientas nerastas";
    private const string ProgramNotFound = "Programa nerasta";
    private const string ProgramRequired = "Pasirinkite programą";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;
    private static readonly Guid Deadlift = CatalogueExercises.Deadlift;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- Assign and see Targets ---

    [Fact]
    public async Task Assign_Returns204_AndTheClientSeesEveryExercise_WithStartingWeightAndNoRecord()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await CreateProgramAsync(coach,
            (Squat, new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m }),
            (Bench, new { sets = 4, minReps = 6, maxReps = 10, startingWeight = 47.5m, increment = 2.5m, deloadPercentage = 0.15m, failureLimit = 3 }));

        var response = await AssignAsync(coach, gym.Client.Id, programId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(
            [
                // The parameters are the normalized JSON stored at creation: the squat's left-out defaults are filled in.
                new TargetItem(Squat, "Pritūpimas", DoubleProgression, 3, new Parameters(3, 5, 8, 60m, 5m, 0.1m, 2), 60m, null),
                new TargetItem(Bench, "Spaudimas gulint", DoubleProgression, 4, new Parameters(4, 6, 10, 47.5m, 2.5m, 0.15m, 3), 47.5m, null),
            ],
            await TargetsOfAsync(gym.Client));
    }

    [Fact]
    public async Task Assign_StoresTheActiveProgramAndAFreshStatePerExercise_InTheCallersGym()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await CreateProgramAsync(coach, (Squat, StartingAt(60m)), (Bench, StartingAt(47.5m)));

        Assert.Equal(HttpStatusCode.NoContent, (await AssignAsync(coach, gym.Client.Id, programId)).StatusCode);

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var client = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == gym.Client.Id, Ct);
        Assert.Equal(programId, client.ActiveProgramId);
        var states = await db.ExerciseStates.IgnoreQueryFilters().Where(s => s.ClientId == gym.Client.Id).OrderBy(s => s.Target).ToListAsync(Ct);
        Assert.Equal([Bench, Squat], states.Select(s => s.ExerciseId));
        Assert.All(states, state =>
        {
            Assert.Equal(gym.Id, state.TenantId);
            Assert.Null(state.Record);
            Assert.Equal(0, FailureCountOf(state));
        });
        Assert.Equal([47.5m, 60m], states.Select(s => s.Target));
    }

    [Fact]
    public async Task Targets_WithoutAnActiveProgram_ReturnsAnEmptyList()
    {
        var gym = await factory.SeedGymAsync();
        var client = await factory.CreateClientForAsync(gym.Client);

        var response = await client.GetAsync("/me/targets", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<TargetItem[]>(Ct))!);
    }

    [Fact]
    public async Task Targets_WeightsAreJsonNumbersOfKg()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await CreateProgramAsync(coach, (Squat, StartingAt(60m)));
        await AssignSucceedsAsync(coach, gym.Client.Id, programId);
        await SetStateAsync(gym.Client.Id, Squat, target: 62.5m, record: 74m, failureCount: 0);

        var client = await factory.CreateClientForAsync(gym.Client);
        using var document = JsonDocument.Parse(await client.GetStringAsync("/me/targets", Ct));

        var squat = Assert.Single(document.RootElement.EnumerateArray().ToArray());
        Assert.Equal(JsonValueKind.Number, squat.GetProperty("target").ValueKind);
        Assert.Equal(62.5m, squat.GetProperty("target").GetDecimal());
        Assert.Equal(JsonValueKind.Number, squat.GetProperty("record").ValueKind);
        Assert.Equal(74m, squat.GetProperty("record").GetDecimal());
    }

    // --- Reassignment ---

    [Fact]
    public async Task Reassign_ASharedExercise_TargetBecomesTheNewProgramsStartingWeight()
    {
        var (gym, _, newProgramId) = await AssignOldProgramAndCreateNewAsync();
        await SetStateAsync(gym.Client.Id, Squat, target: 70m, record: 85.3m, failureCount: 1);

        await AssignSucceedsAsync(await factory.CreateClientForAsync(gym.Coach), gym.Client.Id, newProgramId);

        Assert.Equal(80m, (await StateAsync(gym.Client.Id, Squat)).Target);
        Assert.Equal(80m, (await TargetsOfAsync(gym.Client)).Single(t => t.ExerciseId == Squat).Target);
    }

    [Fact]
    public async Task Reassign_ASharedExercise_FailureCounterBecomesZero()
    {
        var (gym, _, newProgramId) = await AssignOldProgramAndCreateNewAsync();
        await SetStateAsync(gym.Client.Id, Squat, target: 70m, record: 85.3m, failureCount: 1);

        await AssignSucceedsAsync(await factory.CreateClientForAsync(gym.Coach), gym.Client.Id, newProgramId);

        Assert.Equal(0, FailureCountOf(await StateAsync(gym.Client.Id, Squat)));
    }

    [Fact]
    public async Task Reassign_ASharedExercise_RecordCarriesOverUnchanged()
    {
        var (gym, _, newProgramId) = await AssignOldProgramAndCreateNewAsync();
        await SetStateAsync(gym.Client.Id, Squat, target: 70m, record: 85.3m, failureCount: 1);

        await AssignSucceedsAsync(await factory.CreateClientForAsync(gym.Coach), gym.Client.Id, newProgramId);

        Assert.Equal(85.3m, (await StateAsync(gym.Client.Id, Squat)).Record);
        Assert.Equal(85.3m, (await TargetsOfAsync(gym.Client)).Single(t => t.ExerciseId == Squat).Record);
    }

    [Fact]
    public async Task Reassign_OldOnlyExercisesAreNotListedButKeepTheirState_NewOnlyExercisesStartFresh()
    {
        var (gym, _, newProgramId) = await AssignOldProgramAndCreateNewAsync();
        await SetStateAsync(gym.Client.Id, Bench, target: 50m, record: 60.2m, failureCount: 1);

        await AssignSucceedsAsync(await factory.CreateClientForAsync(gym.Coach), gym.Client.Id, newProgramId);

        var targets = await TargetsOfAsync(gym.Client);
        Assert.Equal([Squat, Deadlift], targets.Select(t => t.ExerciseId));
        var deadlift = targets[1];
        Assert.Equal(100m, deadlift.Target);
        Assert.Null(deadlift.Record);
        Assert.Equal(0, FailureCountOf(await StateAsync(gym.Client.Id, Deadlift)));

        var bench = await StateAsync(gym.Client.Id, Bench);
        Assert.Equal(50m, bench.Target);
        Assert.Equal(60.2m, bench.Record);
        Assert.Equal(1, FailureCountOf(bench));
    }

    [Fact]
    public async Task AssignTheActiveProgramAgain_ResetsTargetAndFailureCounter_KeepsTheRecord()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await CreateProgramAsync(coach, (Squat, StartingAt(60m)));
        await AssignSucceedsAsync(coach, gym.Client.Id, programId);
        await SetStateAsync(gym.Client.Id, Squat, target: 70m, record: 85.3m, failureCount: 1);

        var response = await AssignAsync(coach, gym.Client.Id, programId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var state = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal(60m, state.Target);
        Assert.Equal(0, FailureCountOf(state));
        Assert.Equal(85.3m, state.Record);
    }

    // --- Missing, foreign and invalid ---

    [Fact]
    public async Task Assign_AnotherCoachsProgramInTheSameGym_Returns404_AndChangesNothing()
    {
        var (gym, oldProgramId, _) = await AssignOldProgramAndCreateNewAsync();
        await SetStateAsync(gym.Client.Id, Squat, target: 70m, record: 85.3m, failureCount: 1);
        var otherCoach = await factory.CreateClientForAsync(await factory.AddCoachAsync(gym));
        var otherProgramId = await CreateProgramAsync(otherCoach, (Squat, StartingAt(80m)));

        var response = await AssignAsync(await factory.CreateClientForAsync(gym.Coach), gym.Client.Id, otherProgramId);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ProgramNotFound);
        Assert.Equal(oldProgramId, await ActiveProgramOfAsync(gym.Client.Id));
        var squat = await StateAsync(gym.Client.Id, Squat);
        Assert.Equal(70m, squat.Target);
        Assert.Equal(1, FailureCountOf(squat));
    }

    [Fact]
    public async Task Assign_ToAnotherCoachsClientInTheSameGym_Returns404()
    {
        var gym = await factory.SeedGymAsync();
        var otherCoachUser = await factory.AddCoachAsync(gym);
        var otherCoach = await factory.CreateClientForAsync(otherCoachUser);
        var programId = await CreateProgramAsync(otherCoach, (Squat, StartingAt(60m)));

        // gym.Client is coached by gym.Coach, not by the other coach.
        var response = await AssignAsync(otherCoach, gym.Client.Id, programId);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ClientNotFound);
        Assert.Null(await ActiveProgramOfAsync(gym.Client.Id));
        Assert.Equal(0, await CountStatesAsync(gym.Client.Id));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("the coach themselves")]
    [InlineData("another coach")]
    public async Task Assign_ToAUserWhoIsNotTheCallersClient_Returns404(string target)
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await CreateProgramAsync(coach, (Squat, StartingAt(60m)));
        var targetId = target switch
        {
            "owner" => gym.Owner.Id,
            "the coach themselves" => gym.Coach.Id,
            "another coach" => (await factory.AddCoachAsync(gym)).Id,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
        };

        var response = await AssignAsync(coach, targetId, programId);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ClientNotFound);
        Assert.Null(await ActiveProgramOfAsync(targetId));
        Assert.Equal(0, await CountStatesAsync(targetId));
    }

    [Fact]
    public async Task Assign_AnUnknownClient_Returns404()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await CreateProgramAsync(coach, (Squat, StartingAt(60m)));

        var response = await AssignAsync(coach, Guid.NewGuid(), programId);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ClientNotFound);
    }

    [Fact]
    public async Task Assign_AnUnknownProgram_Returns404()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await AssignAsync(coach, gym.Client.Id, Guid.NewGuid());

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ProgramNotFound);
        Assert.Null(await ActiveProgramOfAsync(gym.Client.Id));
    }

    [Theory]
    [InlineData("no program id")]
    [InlineData("null program id")]
    public async Task Assign_WithoutAProgramId_Returns400(string invalid)
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        object body = invalid == "no program id" ? new { } : new { programId = (Guid?)null };

        var response = await coach.PutAsJsonAsync($"/clients/{gym.Client.Id}/program", body, Ct);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, ProgramRequired);
        Assert.Null(await ActiveProgramOfAsync(gym.Client.Id));
    }

    [Fact]
    public async Task Assign_AForeignClientWithAForeignProgram_ReportsTheClientFirst()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var programB = await CreateProgramAsync(await factory.CreateClientForAsync(gymB.Coach), (Squat, StartingAt(60m)));

        var response = await AssignAsync(await factory.CreateClientForAsync(gymA.Coach), gymB.Client.Id, programB);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, ClientNotFound);
    }

    // --- Gym isolation ---

    [Fact]
    public async Task Assign_AnotherGymsProgram_GetsTheSameResponseAsAMissingProgram()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var coachA = await factory.CreateClientForAsync(gymA.Coach);
        var programB = await CreateProgramAsync(await factory.CreateClientForAsync(gymB.Coach), (Squat, StartingAt(60m)));

        var foreign = await AssignAsync(coachA, gymA.Client.Id, programB);
        var missing = await AssignAsync(coachA, gymA.Client.Id, Guid.NewGuid());

        await AssertSameProblemAsync(missing, foreign, HttpStatusCode.NotFound, ProgramNotFound);
        Assert.Null(await ActiveProgramOfAsync(gymA.Client.Id));
    }

    [Fact]
    public async Task Assign_ToAnotherGymsClient_GetsTheSameResponseAsAMissingClient()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var coachA = await factory.CreateClientForAsync(gymA.Coach);
        var programA = await CreateProgramAsync(coachA, (Squat, StartingAt(60m)));

        var foreign = await AssignAsync(coachA, gymB.Client.Id, programA);
        var missing = await AssignAsync(coachA, Guid.NewGuid(), programA);

        await AssertSameProblemAsync(missing, foreign, HttpStatusCode.NotFound, ClientNotFound);
        Assert.Null(await ActiveProgramOfAsync(gymB.Client.Id));
        Assert.Equal(0, await CountStatesAsync(gymB.Client.Id));
    }

    [Fact]
    public async Task Targets_NeverShowAnotherGymsStates()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var coachA = await factory.CreateClientForAsync(gymA.Coach);
        var coachB = await factory.CreateClientForAsync(gymB.Coach);
        await AssignSucceedsAsync(coachA, gymA.Client.Id, await CreateProgramAsync(coachA, (Squat, StartingAt(60m))));
        await AssignSucceedsAsync(coachB, gymB.Client.Id, await CreateProgramAsync(coachB, (Squat, StartingAt(100m)), (Bench, StartingAt(80m))));

        var targets = await TargetsOfAsync(gymA.Client);

        var squat = Assert.Single(targets);
        Assert.Equal(Squat, squat.ExerciseId);
        Assert.Equal(60m, squat.Target);
    }

    // --- Who may assign and see Targets ---

    [Fact]
    public async Task Assign_ByAnOwnerWhoIsAlsoCoach_ToTheirOwnClient_Returns204()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddRoleAsync(gym.Owner, Roles.Coach);
        var ownersClient = await factory.AddClientAsync(gym);
        await SetCoachAsync(ownersClient.Id, gym.Owner.Id);
        var owner = await factory.CreateClientForAsync(gym.Owner);
        var programId = await CreateProgramAsync(owner, (Squat, StartingAt(60m)));

        var response = await AssignAsync(owner, ownersClient.Id, programId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(programId, await ActiveProgramOfAsync(ownersClient.Id));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("client")]
    [InlineData("platform-admin")]
    public async Task Assign_ByOwnerWithoutCoachRoleClientOrAdmin_Returns403(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var programId = await CreateProgramAsync(await factory.CreateClientForAsync(gym.Coach), (Squat, StartingAt(60m)));
        var caller = callerRole == Roles.PlatformAdmin
            ? await factory.CreateClientForAdminAsync()
            : await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await AssignAsync(caller, gym.Client.Id, programId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(await ActiveProgramOfAsync(gym.Client.Id));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("coach")]
    [InlineData("platform-admin")]
    public async Task Targets_ByCoachOwnerOrAdminWithoutClientRole_Returns403(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var caller = callerRole == Roles.PlatformAdmin
            ? await factory.CreateClientForAdminAsync()
            : await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await caller.GetAsync("/me/targets", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AssignAndTargets_WithoutToken_Return401()
    {
        var anonymous = factory.CreateClient();

        var assigned = await AssignAsync(anonymous, Guid.NewGuid(), Guid.NewGuid());
        var targets = await anonymous.GetAsync("/me/targets", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, assigned.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, targets.StatusCode);
    }

    // --- Helpers ---

    /// <summary>
    /// A Gym whose client has the old program (squat 60 kg, bench 47,5 kg) assigned, and a new program of the same coach
    /// (squat 80 kg, deadlift 100 kg) not yet assigned.
    /// </summary>
    private async Task<(SeededGym Gym, Guid OldProgramId, Guid NewProgramId)> AssignOldProgramAndCreateNewAsync()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var oldProgramId = await CreateProgramAsync(coach, (Squat, StartingAt(60m)), (Bench, StartingAt(47.5m)));
        var newProgramId = await CreateProgramAsync(coach, (Squat, StartingAt(80m)), (Deadlift, StartingAt(100m)));
        await AssignSucceedsAsync(coach, gym.Client.Id, oldProgramId);
        return (gym, oldProgramId, newProgramId);
    }

    private static object StartingAt(decimal startingWeight) =>
        new { sets = 3, minReps = 5, maxReps = 8, startingWeight, increment = 5m };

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

    private static Task<HttpResponseMessage> AssignAsync(HttpClient caller, Guid clientId, Guid programId) =>
        caller.PutAsJsonAsync($"/clients/{clientId}/program", new { programId }, Ct);

    private static async Task AssignSucceedsAsync(HttpClient coach, Guid clientId, Guid programId) =>
        Assert.Equal(HttpStatusCode.NoContent, (await AssignAsync(coach, clientId, programId)).StatusCode);

    private async Task<TargetItem[]> TargetsOfAsync(SeededUser client)
    {
        var http = await factory.CreateClientForAsync(client);
        return (await http.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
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

    private async Task<int> CountStatesAsync(Guid clientId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.ExerciseStates.IgnoreQueryFilters().CountAsync(s => s.ClientId == clientId, Ct);
    }

    private async Task<Guid?> ActiveProgramOfAsync(Guid userId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId).Select(u => u.ActiveProgramId).SingleAsync(Ct);
    }

    private async Task SetCoachAsync(Guid clientId, Guid coachId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var client = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == clientId, Ct);
        client.CoachId = coachId;
        await db.SaveChangesAsync(Ct);
    }

    private static int FailureCountOf(ClientExerciseState state)
    {
        using var json = JsonDocument.Parse(state.SchemeState);
        return json.RootElement.GetProperty("failureCount").GetInt32();
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(detail, problem!.Detail);
    }

    /// <summary>A foreign ID gets exactly the response a missing one gets: same status, title and detail.</summary>
    private static async Task AssertSameProblemAsync(HttpResponseMessage missing, HttpResponseMessage foreign, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, missing.StatusCode);
        Assert.Equal(status, foreign.StatusCode);
        var missingProblem = (await missing.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!;
        var foreignProblem = (await foreign.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!;
        Assert.Equal(detail, foreignProblem.Detail);
        Assert.Equal(missingProblem.Title, foreignProblem.Title);
        Assert.Equal(missingProblem.Detail, foreignProblem.Detail);
    }

    private sealed record CreatedProgram(Guid Id);

    private sealed record TargetItem(
        Guid ExerciseId, string ExerciseName, string SchemeKey, int Sets, Parameters Parameters, decimal Target, decimal? Record);

    private sealed record Parameters(
        int Sets, int MinReps, int MaxReps, decimal StartingWeight, decimal Increment, decimal DeloadPercentage, int FailureLimit);
}
