using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;
using static Plates.Api.Tests.Infrastructure.ProgressTestApi;

namespace Plates.Api.Tests;

/// <summary>
/// <c>GET /clients</c> and <c>GET /clients/{id}/decisions</c>: a coach sees their own clients with the Stuck count, and a
/// client's workouts with every decision and its reason. Every workout of a test is submitted at its own instant
/// (<see cref="ProgressTestApi.SubmitAtAsync"/>), later submits later.
/// </summary>
[Collection(ApiCollection.Name)]
public class CoachClientViewTests(PlatesApiFactory factory)
{
    private const string ClientNotFound = "Klientas nerastas";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;
    private static readonly Guid Deadlift = CatalogueExercises.Deadlift;
    private static readonly Guid OverheadPress = CatalogueExercises.OverheadPress;
    private static readonly Guid BarbellRow = CatalogueExercises.BarbellRow;
    private static readonly Guid FrontSquat = CatalogueExercises.FrontSquat;

    private static readonly TimeSpan First = TimeSpan.FromSeconds(-40);
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(-30);
    private static readonly TimeSpan Third = TimeSpan.FromSeconds(-20);
    private static readonly TimeSpan Fourth = TimeSpan.FromSeconds(-10);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- GET /clients ---

    [Fact]
    public async Task List_ShowsOwnClientsWithNameProgramAndStuck_NotAnotherCoachsClients()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramAsync((Squat, SquatParameters));
        await coach.AssignAsync(gym.Client.Id, programId);
        var withoutProgram = await factory.AddClientAsync(gym);
        var otherCoach = await factory.AddCoachAsync(gym);
        var othersClient = await factory.AddClientAsync(gym);
        await factory.SetCoachAsync(othersClient.Id, otherCoach.Id);

        var clients = await coach.ClientsAsync();

        ClientSummaryItem[] expected =
        [
            new(gym.Client.Id, gym.Client.DisplayName, programId, ProgramName, 0),
            new(withoutProgram.Id, withoutProgram.DisplayName, null, null, 0),
        ];
        Assert.Equal(expected.OrderBy(c => c.DisplayName, StringComparer.Ordinal), clients);
    }

    [Fact]
    public async Task List_ACoachWithoutClients_GetsAnEmptyList()
    {
        var gym = await factory.SeedGymAsync();
        var newCoach = await factory.CreateClientForAsync(await factory.AddCoachAsync(gym));

        Assert.Empty(await newCoach.ClientsAsync());
    }

    [Fact]
    public async Task List_AnOwnerWhoIsAlsoACoach_SeesTheirOwnClientsOnly()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddRoleAsync(gym.Owner, Roles.Coach);
        var ownClient = await factory.AddClientAsync(gym);
        await factory.SetCoachAsync(ownClient.Id, gym.Owner.Id);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var clients = await owner.ClientsAsync();

        Assert.Equal([new ClientSummaryItem(ownClient.Id, ownClient.DisplayName, null, null, 0)], clients);
    }

    // --- Stuck ---

    [Fact]
    public async Task Stuck_CountsFailureDeloadAndLimit_NotIncreaseHoldOrAnExerciseWithoutAWorkout()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var programId = await coach.CreateProgramAsync(
            (Squat, StartingAt(60m)),
            (Bench, StartingAt(50m)),
            (Deadlift, StartingAt(100m)),
            (OverheadPress, StartingAt(40m)),
            (BarbellRow, StartingAt(497.5m)),
            (FrontSquat, StartingAt(70m)));
        await coach.AssignAsync(gym.Client.Id, programId);
        var client = await factory.CreateClientForAsync(gym.Client);

        await factory.SubmitSucceedsAtAsync(client, First, null,
            (Squat, Sets(60m, 8, 8, 8)),
            (Bench, Sets(50m, 8, 7, 6)),
            (Deadlift, Sets(100m, 7, 6, 4)),
            (OverheadPress, Sets(40m, 7, 6, 4)),
            (BarbellRow, Sets(497.5m, 8, 8, 8)));
        await factory.SubmitSucceedsAtAsync(client, Second, null, (OverheadPress, Sets(40m, 7, 6, 4)));

        // The setup really produced each decision: the newest workout first.
        var decisions = await coach.DecisionsAsync(gym.Client.Id);
        Assert.Equal(["Deload"], decisions[0].Exercises.Select(e => e.Code));
        Assert.Equal(["Increase", "Hold", "Failure", "Failure", "Limit"], decisions[1].Exercises.Select(e => e.Code));
        Assert.Equal(3, await coach.StuckOfAsync(gym.Client.Id));
    }

    [Fact]
    public async Task Stuck_FollowsTheLatestSubmittedWorkoutOfEachExercise()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, StartingAt(60m)), (Bench, StartingAt(50m))));
        var client = await factory.CreateClientForAsync(gym.Client);

        // Squat: Failure, then Increase (not stuck). Bench: Increase, then Failure (stuck).
        await factory.SubmitSucceedsAtAsync(client, First, null, (Squat, Sets(60m, 7, 6, 4)), (Bench, Sets(50m, 8, 8, 8)));
        await factory.SubmitSucceedsAtAsync(client, Second, null, (Squat, Sets(60m, 8, 8, 8)), (Bench, Sets(55m, 7, 6, 4)));

        Assert.Equal(1, await coach.StuckOfAsync(gym.Client.Id));
    }

    /// <summary>
    /// A late-logged workout (an older Date, submitted last) is the latest for Stuck, because the engine progressed the
    /// state in submit order; the decisions list still shows it by its Date (author's decision, 2026-12-06).
    /// </summary>
    [Fact]
    public async Task Stuck_ALateLoggedWorkout_IsTheLatest_WhileTheDecisionsListOrdersByDate()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, StartingAt(60m))));
        var client = await factory.CreateClientForAsync(gym.Client);
        var today = DateTimeOffset.UtcNow.AddMinutes(-2);

        var failure = await factory.SubmitSucceedsAtAsync(client, First, today, (Squat, Sets(60m, 7, 6, 4)));
        var lateIncrease = await factory.SubmitSucceedsAtAsync(client, Second, today.AddDays(-3), (Squat, Sets(60m, 8, 8, 8)));

        Assert.Equal(0, await coach.StuckOfAsync(gym.Client.Id));
        Assert.Equal([failure.WorkoutId, lateIncrease.WorkoutId], (await coach.DecisionsAsync(gym.Client.Id)).Select(w => w.WorkoutId));
    }

    [Fact]
    public async Task Stuck_AfterReassignment_CountsOnlyTheActiveProgramsExercises()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, StartingAt(60m)), (Deadlift, StartingAt(100m))));
        var client = await factory.CreateClientForAsync(gym.Client);
        await factory.SubmitSucceedsAtAsync(client, First, null, (Squat, Sets(60m, 7, 6, 4)), (Deadlift, Sets(100m, 7, 6, 4)));
        Assert.Equal(2, await coach.StuckOfAsync(gym.Client.Id));

        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Bench, StartingAt(50m))));
        Assert.Equal(0, await coach.StuckOfAsync(gym.Client.Id));

        await factory.SubmitSucceedsAtAsync(client, Second, null, (Bench, Sets(50m, 7, 6, 4)));
        Assert.Equal(1, await coach.StuckOfAsync(gym.Client.Id));
    }

    /// <summary>
    /// Known limitation (author's decision, 2026-12-06): reassignment resets the Failure counter, but an exercise in both
    /// programs keeps its latest saved outcome, so it counts as Stuck until its next workout.
    /// </summary>
    [Fact]
    public async Task Stuck_AnExerciseInBothPrograms_CountsUntilItsNextWorkout()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, StartingAt(60m))));
        var client = await factory.CreateClientForAsync(gym.Client);
        await factory.SubmitSucceedsAtAsync(client, First, null, (Squat, Sets(60m, 7, 6, 4)));

        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, StartingAt(60m)), (Bench, StartingAt(50m))));
        Assert.Equal(1, await coach.StuckOfAsync(gym.Client.Id));

        await factory.SubmitSucceedsAtAsync(client, Second, null, (Squat, Sets(60m, 8, 8, 8)));
        Assert.Equal(0, await coach.StuckOfAsync(gym.Client.Id));
    }

    // --- GET /clients/{id}/decisions ---

    [Fact]
    public async Task Decisions_ShowEachExercisesNameTargetCodeReasonCounterAndRecord()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, SquatParameters), (Bench, BenchParameters)));
        var client = await factory.CreateClientForAsync(gym.Client);

        var saved = await factory.SubmitSucceedsAtAsync(client, First, null, (Bench, Sets(47.5m, 7, 5, 4)), (Squat, Sets(60m, 8, 8, 8)));

        var decisions = await coach.DecisionsAsync(gym.Client.Id);

        var workout = Assert.Single(decisions);
        Assert.Equal(saved.WorkoutId, workout.WorkoutId);
        Assert.Equal(saved.Date, workout.Date);
        Assert.Equal(
            [
                new OutcomeItem(Bench, "Spaudimas gulint", 47.5m, "Failure", FailureReason, 1, 58.6m),
                new OutcomeItem(Squat, "Pritūpimas", 65m, "Increase", IncreaseReason, 0, 76.0m),
            ],
            workout.Exercises);
    }

    [Fact]
    public async Task Decisions_AreNewestFirst_ByDateThenSubmittedAt()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, StartingAt(60m))));
        var client = await factory.CreateClientForAsync(gym.Client);
        var today = DateTimeOffset.UtcNow.AddMinutes(-2);

        var threeDaysAgo = await factory.SubmitSucceedsAtAsync(client, First, today.AddDays(-3), (Squat, Sets(60m, 8, 7, 6)));
        var yesterdayFirst = await factory.SubmitSucceedsAtAsync(client, Second, today.AddDays(-1), (Squat, Sets(60m, 8, 7, 6)));
        var yesterdayLater = await factory.SubmitSucceedsAtAsync(client, Third, today.AddDays(-1), (Squat, Sets(60m, 8, 7, 6)));
        var twoDaysAgoLogged = await factory.SubmitSucceedsAtAsync(client, Fourth, today.AddDays(-2), (Squat, Sets(60m, 8, 7, 6)));

        var decisions = await coach.DecisionsAsync(gym.Client.Id);

        Assert.Equal(
            [yesterdayLater.WorkoutId, yesterdayFirst.WorkoutId, twoDaysAgoLogged.WorkoutId, threeDaysAgo.WorkoutId],
            decisions.Select(w => w.WorkoutId));
        Assert.Equal(
            [DateOnly.FromDateTime(today.AddDays(-1).UtcDateTime), DateOnly.FromDateTime(today.AddDays(-1).UtcDateTime),
             DateOnly.FromDateTime(today.AddDays(-2).UtcDateTime), DateOnly.FromDateTime(today.AddDays(-3).UtcDateTime)],
            decisions.Select(w => w.Date));
    }

    [Fact]
    public async Task Decisions_IncludeWorkoutsOfAReplacedProgram()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Deadlift, StartingAt(100m))));
        var client = await factory.CreateClientForAsync(gym.Client);
        var old = await factory.SubmitSucceedsAtAsync(client, First, null, (Deadlift, Sets(100m, 8, 8, 8)));
        await coach.AssignAsync(gym.Client.Id, await coach.CreateProgramAsync((Squat, StartingAt(60m))));
        var current = await factory.SubmitSucceedsAtAsync(client, Second, null, (Squat, Sets(60m, 8, 8, 8)));

        var decisions = await coach.DecisionsAsync(gym.Client.Id);

        Assert.Equal([current.WorkoutId, old.WorkoutId], decisions.Select(w => w.WorkoutId));
        Assert.Equal("Mirties trauka", Assert.Single(decisions[1].Exercises).ExerciseName);
    }

    [Fact]
    public async Task Decisions_AClientWithoutWorkouts_GetsAnEmptyList()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        Assert.Empty(await coach.DecisionsAsync(gym.Client.Id));
    }

    [Fact]
    public async Task Decisions_AnotherCoachsClient_AMissingClient_AndGymBsClient_Get404WithTheSameBody()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var otherCoach = await factory.AddCoachAsync(gymA);
        var othersClient = await factory.AddClientAsync(gymA);
        await factory.SetCoachAsync(othersClient.Id, otherCoach.Id);
        var coach = await factory.CreateClientForAsync(gymA.Coach);

        var bodies = new List<ProblemDetails>();
        foreach (var clientId in new[] { othersClient.Id, Guid.NewGuid(), gymB.Client.Id })
        {
            var response = await coach.GetAsync($"/clients/{clientId}/decisions", Ct);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            bodies.Add((await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!);
        }

        Assert.All(bodies, body => Assert.Equal(
            (bodies[0].Type, bodies[0].Title, bodies[0].Status, ClientNotFound),
            (body.Type, body.Title, body.Status, body.Detail)));
    }

    /// <summary>A gym user that is not the caller's client (the coach themself, the owner) is not found either.</summary>
    [Theory]
    [InlineData(Roles.Coach)]
    [InlineData(Roles.Owner)]
    public async Task Decisions_AUserWhoIsNotTheCallersClient_Gets404(string role)
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.GetAsync($"/clients/{gym.UserInRole(role).Id}/decisions", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ClientNotFound, (await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!.Detail);
    }

    // --- Permissions ---

    [Theory]
    [InlineData(Roles.Owner, "/clients")]
    [InlineData(Roles.Owner, "/clients/{client}/decisions")]
    [InlineData(Roles.Client, "/clients")]
    [InlineData(Roles.Client, "/clients/{client}/decisions")]
    public async Task AnOwnerWithoutTheCoachRole_AndAClient_Get403(string role, string path)
    {
        var gym = await factory.SeedGymAsync();
        var caller = await factory.CreateClientForAsync(gym.UserInRole(role));

        var response = await caller.GetAsync(path.Replace("{client}", gym.Client.Id.ToString()), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/clients")]
    [InlineData("/clients/{client}/decisions")]
    public async Task WithoutAToken_Gets401(string path)
    {
        var gym = await factory.SeedGymAsync();

        var response = await factory.CreateClient().GetAsync(path.Replace("{client}", gym.Client.Id.ToString()), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ViewClientProgress_IsGrantedToTheCoachRoleOnly()
    {
        Assert.Equal(512, (int)Permission.ViewClientProgress);
        Assert.True(RolePermissions.For([Roles.Coach]).Grants(Permission.ViewClientProgress));
        Assert.False(RolePermissions.For([Roles.Owner]).Grants(Permission.ViewClientProgress));
        Assert.False(RolePermissions.For([Roles.Client]).Grants(Permission.ViewClientProgress));
        Assert.False(RolePermissions.For([Roles.PlatformAdmin]).Grants(Permission.ViewClientProgress));
    }

    // --- Gym isolation ---

    [Fact]
    public async Task GymIsolation_GymBsClientsWorkoutsAndDecisionsNeverAppearInGymAsViews()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var coachA = await factory.CreateClientForAsync(gymA.Coach);
        var coachB = await factory.CreateClientForAsync(gymB.Coach);
        await coachA.AssignAsync(gymA.Client.Id, await coachA.CreateProgramAsync((Squat, StartingAt(60m))));
        await coachB.AssignAsync(gymB.Client.Id, await coachB.CreateProgramAsync((Squat, StartingAt(60m))));
        var clientA = await factory.CreateClientForAsync(gymA.Client);
        var clientB = await factory.CreateClientForAsync(gymB.Client);
        var workoutA = await factory.SubmitSucceedsAtAsync(clientA, First, null, (Squat, Sets(60m, 8, 8, 8)));
        var workoutB = await factory.SubmitSucceedsAtAsync(clientB, Second, null, (Squat, Sets(60m, 7, 6, 4)));

        var listA = await coachA.ClientsAsync();
        var listB = await coachB.ClientsAsync();

        Assert.Equal([new ClientSummaryItem(gymA.Client.Id, gymA.Client.DisplayName, listA[0].ActiveProgramId, ProgramName, 0)], listA);
        Assert.Equal([new ClientSummaryItem(gymB.Client.Id, gymB.Client.DisplayName, listB[0].ActiveProgramId, ProgramName, 1)], listB);
        Assert.Equal([workoutA.WorkoutId], (await coachA.DecisionsAsync(gymA.Client.Id)).Select(w => w.WorkoutId));
        Assert.Equal([workoutB.WorkoutId], (await coachB.DecisionsAsync(gymB.Client.Id)).Select(w => w.WorkoutId));
        Assert.Equal(HttpStatusCode.NotFound, (await coachA.GetAsync($"/clients/{gymB.Client.Id}/decisions", Ct)).StatusCode);
    }
}
