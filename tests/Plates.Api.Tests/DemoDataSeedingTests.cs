using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Demo;
using Plates.Api.Tests.Infrastructure;
using Plates.Engine;
using static Plates.Api.Tests.Infrastructure.ProgressTestApi;

namespace Plates.Api.Tests;

/// <summary>
/// Slice 17: the section 7 scenario seeded at startup in Development (spec, account decision 8), through the program,
/// assignment and workout handlers, so every state comes from the engine. Each test starts its host(s) on a fresh database.
/// </summary>
public class DemoDataSeedingTests(DemoDatabaseServer server) : IClassFixture<DemoDatabaseServer>
{
    private const string Password = "Demo-password-1";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Startup_SeedsTheDemoGymCoachAndClient_AlthoughThePlatformAdministratorWasBootstrappedFirst()
    {
        await using var host = await StartSeedingHostAsync();

        // The platform administrator is bootstrapped before the seeder, so the database is not empty; seeding still happens.
        await using var db = host.CreateDbContext();
        Assert.True(await db.Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedUserName == PlatesApiFactory.AdminEmail.ToUpperInvariant(), Ct));

        var coachMe = await MeAsync(await host.LoginAsync(DemoDataSeeder.CoachEmail));
        var clientMe = await MeAsync(await host.LoginAsync(DemoDataSeeder.ClientEmail));

        var gym = Assert.Single(await db.Gyms.ToListAsync(Ct));
        Assert.Equal(DemoDataSeeder.GymName, gym.Name);
        Assert.Equal(Plan.UpTo5Clients, gym.Plan);

        Assert.Equal(DemoDataSeeder.CoachName, coachMe.DisplayName);
        Assert.Equal([Roles.Coach, Roles.Owner], coachMe.Roles);
        Assert.Equal(new GymResponse(gym.Id, gym.Name), coachMe.Gym);

        Assert.Equal(DemoDataSeeder.ClientName, clientMe.DisplayName);
        Assert.Equal([Roles.Client], clientMe.Roles);
        Assert.Equal(new GymResponse(gym.Id, gym.Name), clientMe.Gym);
        Assert.Equal(new CoachResponse(coachMe.UserId, DemoDataSeeder.CoachName), clientMe.Coach);
    }

    [Fact]
    public async Task Startup_SeedsTheSection7ProgramAndTheEarlierWorkout_DatedTheDayBeforeTheStartup()
    {
        await using var host = await StartSeedingHostAsync();
        var coach = await host.LoginAsync(DemoDataSeeder.CoachEmail);
        var client = await host.LoginAsync(DemoDataSeeder.ClientEmail);
        var (clientId, programId) = await DemoClientAsync(host);

        // The client sees the Targets 60 kg and 47,5 kg with the Records of the earlier workout.
        var targets = (await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
        Assert.Equal([(Squat, 60m, (decimal?)74.0m), (Bench, 47.5m, (decimal?)58.6m)], targets.Select(t => (t.ExerciseId, t.Target, t.Record)));

        // The coach sees the client with the program and a Stuck count of 1 (bench, Failure).
        Assert.Equal(
            [new ClientSummaryItem(clientId, DemoDataSeeder.ClientName, programId, DemoDataSeeder.ProgramName, 1)],
            await coach.ClientsAsync());

        // The one earlier workout: dated the day before the startup, submitted at the startup time.
        var earlier = Assert.Single(await coach.DecisionsAsync(clientId));
        Assert.Equal(DateOnly.FromDateTime(host.StartedAt.UtcDateTime).AddDays(-1), earlier.Date);
        Assert.Equal(
            [
                new OutcomeItem(Squat, "Pritūpimas", 60m, "Hold", HoldReason, 0, 74.0m),
                new OutcomeItem(Bench, "Spaudimas gulint", 47.5m, "Failure", FailureReason, 1, 58.6m),
            ],
            earlier.Exercises);

        await using var db = host.CreateDbContext();
        Assert.Equal(host.StartedAt, (await db.Workouts.IgnoreQueryFilters().SingleAsync(Ct)).SubmittedAt);
    }

    [Fact]
    public async Task SeededData_RunsTheSecondHalfOfSection7_TheCoachSeesBothDecisions_A1000KgSetIsRejected()
    {
        await using var host = await StartSeedingHostAsync();
        var coach = await host.LoginAsync(DemoDataSeeder.CoachEmail);
        var client = await host.LoginAsync(DemoDataSeeder.ClientEmail);
        var (clientId, _) = await DemoClientAsync(host);
        var earlierId = Assert.Single(await coach.DecisionsAsync(clientId)).WorkoutId;

        // Today, after the startup: squat 60 × 8, 8, 8 → 65 kg Increase, Record 76,0; bench 47,5 × 7, 5, 4 → 42,5 kg Deload.
        HttpResponseMessage response;
        using (host.Clock.Freeze(TimeSpan.Zero, out var now))
        {
            response = await client.PostWorkoutAsync(Guid.NewGuid(), now, (Squat, Sets(60m, 8, 8, 8)), (Bench, Sets(47.5m, 7, 5, 4)));
        }

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var today = (await response.Content.ReadFromJsonAsync<WorkoutItem>(Ct))!;
        OutcomeItem[] todaysOutcomes =
        [
            new(Squat, "Pritūpimas", 65m, "Increase", IncreaseReason, 0, 76.0m),
            new(Bench, "Spaudimas gulint", 42.5m, "Deload", DeloadReason, 0, 58.6m),
        ];
        Assert.Equal(todaysOutcomes, today.Exercises);

        // The coach sees both decisions with reasons, newest first.
        var decisions = await coach.DecisionsAsync(clientId);
        Assert.Equal([today.WorkoutId, earlierId], decisions.Select(w => w.WorkoutId));
        Assert.Equal(todaysOutcomes, decisions[0].Exercises);
        Assert.Equal(1, await coach.StuckOfAsync(clientId));

        // A workout with a 1000 kg set is rejected with the engine's rule 1 error and changes nothing.
        var targets = (await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
        (decimal Kg, int Reps)[] sets = [(1000m, 8), (65m, 8), (65m, 8)];
        var rejected = await client.PostWorkoutAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, (Squat, sets));

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        using var body = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync(Ct));
        Assert.Equal(EngineErrorsFor(targets, Squat, sets), body.RootElement.GetProperty("errors").Deserialize<ErrorItem[]>(JsonSerializerOptions.Web));

        var targetsAfter = (await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
        Assert.Equal([(Squat, 65m, (decimal?)76.0m), (Bench, 42.5m, (decimal?)58.6m)], targetsAfter.Select(t => (t.ExerciseId, t.Target, t.Record)));
        Assert.Equal([today.WorkoutId, earlierId], (await coach.DecisionsAsync(clientId)).Select(w => w.WorkoutId));
    }

    [Fact]
    public async Task SecondStartup_OnTheSameDatabase_SeedsNothing_AndLogsThatAGymExists()
    {
        var connectionString = await server.CreateDatabaseAsync();
        await using (await StartSeedingHostAsync(connectionString))
        {
        }

        await using var second = await StartSeedingHostAsync(connectionString);

        await using var db = second.CreateDbContext();
        Assert.Equal(1, await db.Gyms.CountAsync(Ct));
        Assert.Equal(1, await db.Workouts.IgnoreQueryFilters().CountAsync(Ct));
        Assert.Contains(second.Logs.MessagesOf(nameof(DemoDataSeeder)), m => m.Contains("Gym already exists"));
    }

    [Fact]
    public async Task NoPassword_SeedsNothing_AndLogsWhy()
    {
        await using var host = new DemoHost(await server.CreateDatabaseAsync(), Environments.Development, password: null);
        host.Start();

        await AssertNothingSeededAsync(host);
        Assert.Contains(host.Logs.MessagesOf(nameof(DemoDataSeeder)), m => m.Contains(DemoDataSeeder.PasswordSetting));
    }

    [Fact]
    public async Task PasswordShorterThanTheMinimum_FailsTheStartup_WithAMessageNamingTheSetting()
    {
        var connectionString = await server.CreateDatabaseAsync();
        var host = new DemoHost(connectionString, Environments.Development, new string('x', User.MinPasswordLength - 1));

        var exception = Assert.Throws<InvalidOperationException>(host.Start);

        Assert.Contains(DemoDataSeeder.PasswordSetting, exception.Message);
        Assert.Contains(User.MinPasswordLength.ToString(), exception.Message);
        await using var db = DemoHost.CreateDbContext(connectionString);
        Assert.False(await db.Gyms.AnyAsync(Ct));
    }

    [Fact]
    public async Task OutsideDevelopment_SeedsNothing_EvenWithThePasswordSet()
    {
        // Production does not migrate at startup, so the database is migrated first.
        var connectionString = await server.CreateDatabaseAsync();
        await using (var migrate = DemoHost.CreateDbContext(connectionString))
        {
            await migrate.Database.MigrateAsync(Ct);
        }

        await using var host = new DemoHost(connectionString, Environments.Production, Password);
        host.Start();

        await AssertNothingSeededAsync(host);
    }

    private async Task<DemoHost> StartSeedingHostAsync(string? connectionString = null)
    {
        var host = new DemoHost(connectionString ?? await server.CreateDatabaseAsync(), Environments.Development, Password);
        host.Start();
        return host;
    }

    private static async Task AssertNothingSeededAsync(DemoHost host)
    {
        await using var db = host.CreateDbContext();
        Assert.False(await db.Gyms.AnyAsync(Ct));
        Assert.False(await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == DemoDataSeeder.CoachEmail || u.Email == DemoDataSeeder.ClientEmail, Ct));
    }

    private static async Task<MeResponse> MeAsync(HttpClient caller) =>
        (await caller.GetFromJsonAsync<MeResponse>("/me", Ct))!;

    /// <summary>The demo client's ID and active program, read from the database.</summary>
    private static async Task<(Guid ClientId, Guid? ProgramId)> DemoClientAsync(DemoHost host)
    {
        await using var db = host.CreateDbContext();
        var client = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoDataSeeder.ClientEmail, Ct);
        return (client.Id, client.ActiveProgramId);
    }

    /// <summary>The errors the engine's rule 1 check gives for these sets against the program as <c>GET /me/targets</c> shows it.</summary>
    private static ErrorItem[] EngineErrorsFor(TargetItem[] program, Guid exerciseId, (decimal Kg, int Reps)[] sets)
    {
        var validator = new WorkoutValidator(exercise => program.Single(t => t.ExerciseId == exercise.ExerciseId).Sets, TimeProvider.System);
        var input = new WorkoutInput(
            [.. program.Select(t => new ProgramExercise(t.ExerciseId, t.SchemeKey, t.Parameters))],
            DateTimeOffset.UtcNow,
            [ExerciseLog.Of(exerciseId, [.. sets.Select(s => new LoggedSet(Weight.FromKg(s.Kg), s.Reps))])]);

        Assert.False(validator.TryValidate(input, out var errors));
        Assert.NotEmpty(errors);
        return [.. errors.Select(e => new ErrorItem(e.ExerciseId, e.SetNumber, e.Message))];
    }
}

/// <summary>
/// Slice 17: the shared test factory runs in Development, where the host loads Plates.Api's user secrets, so it blanks
/// <c>DemoData:Password</c> and a presenter's secret never seeds the test database.
/// </summary>
[Collection(ApiCollection.Name)]
public class DemoDataNotSeededInTestsTests(PlatesApiFactory factory)
{
    [Fact]
    public async Task TheSharedTestFactory_BlanksTheDemoPassword_AndHoldsNoDemoUser()
    {
        Assert.Equal("", factory.Services.GetRequiredService<IConfiguration>()[DemoDataSeeder.PasswordSetting]);

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        Assert.False(await db.Users.IgnoreQueryFilters().AnyAsync(
            u => u.Email == DemoDataSeeder.CoachEmail || u.Email == DemoDataSeeder.ClientEmail, TestContext.Current.CancellationToken));
    }
}
