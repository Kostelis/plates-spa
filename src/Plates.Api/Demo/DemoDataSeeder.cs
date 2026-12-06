using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Programs;
using Plates.Api.Workouts;
using Plates.Engine;

namespace Plates.Api.Demo;

/// <summary>
/// Seeds the design document's section 7 scenario at startup (spec, account decision 8): one Gym, an owner who is also a
/// coach, a client with the section 7 program and the earlier workout. Runs only in Development, with
/// <see cref="PasswordSetting"/> set, when no Gym exists. The Gym and the users are account setup, created directly; the
/// program, the assignment and the workout go through the endpoint handlers, so the engine computes every state.
/// </summary>
public static class DemoDataSeeder
{
    /// <summary>The one password of both demo users, from user secrets or <c>DEMO_PASSWORD</c> in <c>.env</c>.</summary>
    public const string PasswordSetting = "DemoData:Password";

    // Placeholder names, kept here so a rename is one place; the tests read these constants.
    public const string GymName = "Plates demonstracinis klubas";
    public const string CoachEmail = "treneris@plates.example";
    public const string CoachName = "Rūta Trenerė";
    public const string ClientEmail = "klientas@plates.example";
    public const string ClientName = "Mantas Klientas";
    public const string ProgramName = "Jėga A";

    public static async Task SeedDemoDataAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        // Outside Development the demo data does not exist, not even in the log.
        if (!provider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            return;
        }

        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DemoDataSeeder));
        var password = provider.GetRequiredService<IConfiguration>()[PasswordSetting];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("{Setting} is not configured; no demo data seeded", PasswordSetting);
            return;
        }

        if (password.Length < User.MinPasswordLength)
        {
            throw new InvalidOperationException(
                $"{PasswordSetting} must be at least {User.MinPasswordLength} characters long (user secrets, or DEMO_PASSWORD in .env).");
        }

        // Gym is the tenant itself and has no gym filter, so this sees every Gym without a filter bypass. A platform
        // administrator alone has no Gym and does not count.
        var db = provider.GetRequiredService<PlatesDbContext>();
        if (await db.Gyms.AnyAsync())
        {
            logger.LogInformation("A Gym already exists; no demo data seeded");
            return;
        }

        var gym = new Gym { Id = Guid.NewGuid(), Name = GymName, Plan = Plan.UpTo5Clients };
        db.Gyms.Add(gym);
        await db.SaveChangesAsync();

        // Submit opens its own transaction, so the seed is not one transaction. A failure from here leaves a Gym, and the
        // next start would skip, so startup stops and asks for a reset.
        try
        {
            await SeedGymAsync(provider, gym.Id, password);
        }
        catch (Exception e)
        {
            throw new InvalidOperationException(
                "Demo data seeding failed after the demo Gym was created, so the database is partly seeded. " +
                "Reset it (docker compose down -v) and start again.", e);
        }

        logger.LogInformation("Demo data seeded: coach {CoachEmail}, client {ClientEmail}", CoachEmail, ClientEmail);
    }

    /// <summary>
    /// The demo users, then the section 7 program, its assignment and the earlier workout through the handlers, each call
    /// with a fresh database context for the acting user, as one request would have. The handlers are called directly, not
    /// through their routes, so the permission filter does not run; the acting users hold those permissions anyway.
    /// </summary>
    private static async Task SeedGymAsync(IServiceProvider provider, Guid gymId, string password)
    {
        var userManager = provider.GetRequiredService<UserManager<User>>();
        var engine = provider.GetRequiredService<ProgressionEngine>();
        var timeProvider = provider.GetRequiredService<TimeProvider>();

        var coach = await CreateUserAsync(userManager, gymId, CoachEmail, CoachName, password, coachId: null, Roles.Owner, Roles.Coach);
        var client = await CreateUserAsync(userManager, gymId, ClientEmail, ClientName, password, coach.Id, Roles.Client);
        var coachContext = new GymContext(coach.Id, CoachName, new HashSet<string> { Roles.Owner, Roles.Coach }, gymId);
        var clientContext = new GymContext(client.Id, ClientName, new HashSet<string> { Roles.Client }, gymId);

        // The section 7 program: squat 3 × 5–8, +5 kg from 60 kg; bench press 3 × 6–10, +2,5 kg from 47,5 kg.
        var programRequest = new CreateProgramRequest(ProgramName,
        [
            new ProgramExerciseRequest(CatalogueExercises.Squat, DoubleProgressionScheme.SchemeKey, JsonSerializer.SerializeToElement(
                new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m })),
            new ProgramExerciseRequest(CatalogueExercises.BenchPress, DoubleProgressionScheme.SchemeKey, JsonSerializer.SerializeToElement(
                new { sets = 3, minReps = 6, maxReps = 10, startingWeight = 47.5m, increment = 2.5m })),
        ]);
        Guid programId;
        await using (var db = ActingAs(provider, coachContext))
        {
            var created = await ProgramEndpoints.Create(programRequest, coachContext, db, engine, timeProvider);
            programId = Expect<Created<ProgramResponse>>(created.Result, "creating the program").Value!.Id;
        }

        await using (var db = ActingAs(provider, coachContext))
        {
            var assigned = await AssignmentEndpoints.Assign(client.Id, new AssignProgramRequest(programId), coachContext, db, engine);
            Expect<NoContent>(assigned.Result, "assigning the program");
        }

        // The earlier workout, dated the day before the startup; Submit stamps it with the startup time, so the presenter's
        // workout is the later one. Squat 60 × 7, 6, 6; bench 47,5 × 7, 5, 4.
        var workoutRequest = new SubmitWorkoutRequest(Guid.NewGuid(), timeProvider.GetUtcNow().AddDays(-1),
        [
            new WorkoutExerciseRequest(CatalogueExercises.Squat, Sets(60m, 7, 6, 6)),
            new WorkoutExerciseRequest(CatalogueExercises.BenchPress, Sets(47.5m, 7, 5, 4)),
        ]);
        await using (var db = ActingAs(provider, clientContext))
        {
            var submitted = await WorkoutEndpoints.Submit(workoutRequest, clientContext, db, engine, timeProvider);
            Expect<Created<WorkoutResponse>>(submitted.Result, "submitting the earlier workout");
        }
    }

    /// <summary>A database context that sees the data as the acting user's request would (options from DI).</summary>
    private static PlatesDbContext ActingAs(IServiceProvider provider, GymContext gymContext) =>
        ActivatorUtilities.CreateInstance<PlatesDbContext>(provider, gymContext);

    /// <summary>The handler's result as the success type; any other result, a 200 replay included, is an error.</summary>
    private static T Expect<T>(IResult result, string step) where T : IResult =>
        result is T success
            ? success
            : throw new InvalidOperationException($"Demo data: {step} did not succeed: {Describe(result)}");

    private static string Describe(IResult result) => result is ProblemHttpResult problem
        ? $"{problem.StatusCode} {problem.ProblemDetails.Detail} {JsonSerializer.Serialize(problem.ProblemDetails.Extensions)}"
        : result.GetType().Name;

    private static WorkoutSetRequest?[] Sets(decimal kg, params int[] reps) => [.. reps.Select(r => new WorkoutSetRequest(kg, r))];

    private static async Task<User> CreateUserAsync(
        UserManager<User> userManager, Guid gymId, string email, string displayName, string password, Guid? coachId,
        params string[] roles)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = displayName,
            TenantId = gymId,
            CoachId = coachId,
        };
        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await userManager.AddToRolesAsync(user, roles);
        }

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not create the demo user {email}: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        return user;
    }
}
