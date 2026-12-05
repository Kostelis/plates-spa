using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary><c>POST /programs</c> and <c>GET /programs</c>: a coach creates programs and sees their own.</summary>
[Collection(ApiCollection.Name)]
public class ProgramTests(PlatesApiFactory factory)
{
    private const string DoubleProgression = "double-progression";

    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;
    private static readonly Guid Deadlift = CatalogueExercises.Deadlift;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- Create and list ---

    [Fact]
    public async Task Create_SquatAndBench_Returns201WithoutLocation_AndListReturnsItAsSent()
    {
        using var _ = factory.Clock.Freeze(out var now);
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/programs", new
        {
            name = "  Jėga A  ",
            exercises = new[]
            {
                Entry(Squat, new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m, deloadPercentage = 0.1m, failureLimit = 2 }),
                Entry(Bench, new { sets = 3, minReps = 6, maxReps = 10, startingWeight = 47.5m, increment = 2.5m, deloadPercentage = 0.15m, failureLimit = 3 }),
            },
        }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        var created = (await response.Content.ReadFromJsonAsync<ProgramItem>(Ct))!;
        Assert.Equal("Jėga A", created.Name);
        Assert.Equal(now, created.CreatedAt);
        Assert.Equal(
            [
                new ProgramExerciseItem(Squat, "Pritūpimas", DoubleProgression, new Parameters(3, 5, 8, 60m, 5m, 0.1m, 2)),
                new ProgramExerciseItem(Bench, "Spaudimas gulint", DoubleProgression, new Parameters(3, 6, 10, 47.5m, 2.5m, 0.15m, 3)),
            ],
            created.Exercises);

        var listed = Assert.Single((await coach.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!);
        Assert.Equal(created.Id, listed.Id);
        Assert.Equal(created.Name, listed.Name);
        Assert.Equal(created.CreatedAt, listed.CreatedAt);
        Assert.Equal(created.Exercises, listed.Exercises);
    }

    [Fact]
    public async Task Create_StoresTheGymFromTheJwtAndTheCallerAsCoach()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var created = await CreateAsync(coach, "Jėga A", Entry(Squat, SquatParameters()));

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var program = await db.Programs.IgnoreQueryFilters().Include(p => p.Exercises).SingleAsync(p => p.Id == created.Id, Ct);
        Assert.Equal(gym.Id, program.TenantId);
        Assert.Equal(gym.Coach.Id, program.CoachId);
        var exercise = Assert.Single(program.Exercises);
        Assert.Equal(gym.Id, exercise.TenantId);
        Assert.Equal(Squat, exercise.ExerciseId);
        Assert.Equal(DoubleProgression, exercise.SchemeKey);
    }

    [Fact]
    public async Task Create_WithoutDeloadPercentageAndFailureLimit_StoresTenPercentAndTwo()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var created = await CreateAsync(coach, "Jėga A",
            Entry(Squat, new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m }));

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var stored = await db.ProgramExercises.IgnoreQueryFilters().SingleAsync(e => e.ProgramId == created.Id, Ct);
        using var parameters = JsonDocument.Parse(stored.Parameters);
        Assert.Equal(0.1m, parameters.RootElement.GetProperty("deloadPercentage").GetDecimal());
        Assert.Equal(2, parameters.RootElement.GetProperty("failureLimit").GetInt32());
        Assert.Equal(new Parameters(3, 5, 8, 60m, 5m, 0.1m, 2), Assert.Single(created.Exercises).Parameters);
    }

    // --- Invalid requests ---

    [Fact]
    public async Task Create_WithEveryParameterError_Returns400_WithAllErrorsTiedToTheirExercise()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/programs", new
        {
            name = "Jėga A",
            exercises = new[]
            {
                Entry(Squat, new { sets = 0, minReps = 9, maxReps = 8, startingWeight = -5m, increment = 2m, deloadPercentage = 0m, failureLimit = 0 }),
                Entry(Bench, new { sets = 3, minReps = 0, maxReps = 51, startingWeight = 505m, increment = 2.5m, deloadPercentage = 1m }),
                Entry(Deadlift, new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60.3m, increment = 5m }),
            },
        }, Ct);

        Assert.Equal(
            [
                new Error(0, Squat, "Serijų skaičius turi būti bent 1"),
                new Error(0, Squat, "Mažiausias pakartojimų skaičius 9 negali būti didesnis už didžiausią 8"),
                new Error(0, Squat, "Pradinis svoris -5 kg negali būti neigiamas"),
                new Error(0, Squat, "Prieaugis turi būti 2,5 kg kartotinis"),
                new Error(0, Squat, "Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)"),
                new Error(0, Squat, "Nesėkmių riba turi būti bent 1"),
                new Error(1, Bench, "Mažiausias pakartojimų skaičius 0 turi būti nuo 1 iki 50"),
                new Error(1, Bench, "Didžiausias pakartojimų skaičius 51 turi būti nuo 1 iki 50"),
                new Error(1, Bench, "Pradinis svoris 505 kg viršija 500 kg ribą"),
                new Error(1, Bench, "Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)"),
                new Error(2, Deadlift, "Pradinis svoris 60,3 kg turi būti nurodytas 0,5 kg tikslumu"),
            ],
            await ErrorsOfAsync(response));
        Assert.Equal(0, await CountProgramsAsync(gym.Id));
    }

    public static TheoryData<string> InvalidPrograms() =>
    [
        "unknown exercise", "same exercise twice", "empty exercise list", "no exercise list", "empty name", "name too long",
        "unknown scheme key", "no parameters", "malformed parameters",
        "missing exercise id", "null exercise id", "too many sets",
    ];

    [Theory]
    [MemberData(nameof(InvalidPrograms))]
    public async Task Create_WithInvalidProgram_Returns400_WithItsError(string invalid)
    {
        var unknown = Guid.NewGuid();
        var squat = Entry(Squat, SquatParameters());
        (object Request, Error Expected) invalidCase = invalid switch
        {
            "unknown exercise" => (
                new { name = "Jėga A", exercises = new[] { squat, Entry(unknown, SquatParameters()) } },
                new Error(1, unknown, "Pratimo nėra kataloge")),
            "same exercise twice" => (
                new { name = "Jėga A", exercises = new[] { squat, Entry(Bench, SquatParameters()), squat } },
                new Error(2, Squat, "Pratimas programoje nurodytas kelis kartus")),
            "empty exercise list" => (
                new { name = "Jėga A", exercises = Array.Empty<object>() },
                new Error(null, null, "Programoje turi būti bent vienas pratimas")),
            "no exercise list" => (
                new { name = "Jėga A" },
                new Error(null, null, "Programoje turi būti bent vienas pratimas")),
            "empty name" => (
                new { name = "   ", exercises = new[] { squat } },
                new Error(null, null, "Programos pavadinimas negali būti tuščias")),
            "name too long" => (
                new { name = new string('A', 201), exercises = new[] { squat } },
                new Error(null, null, "Programos pavadinimas negali būti ilgesnis nei 200 simbolių")),
            "unknown scheme key" => (
                new { name = "Jėga A", exercises = new object[] { new { exerciseId = Squat, schemeKey = "pyramid", parameters = new { } } } },
                new Error(0, Squat, "Nežinoma progresijos schema")),
            "no parameters" => (
                new { name = "Jėga A", exercises = new object[] { new { exerciseId = Squat, schemeKey = DoubleProgression } } },
                new Error(0, Squat, "Netinkami schemos parametrai")),
            "malformed parameters" => (
                new { name = "Jėga A", exercises = new[] { Entry(Squat, new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m, failureLimt = 3 }) } },
                new Error(0, Squat, "Netinkami schemos parametrai")),
            "missing exercise id" => (
                new { name = "Jėga A", exercises = new object[] { new { schemeKey = DoubleProgression, parameters = SquatParameters() } } },
                new Error(0, null, "Pratimo nėra kataloge")),
            "null exercise id" => (
                new { name = "Jėga A", exercises = new object[] { new { exerciseId = (Guid?)null, schemeKey = DoubleProgression, parameters = SquatParameters() } } },
                new Error(0, null, "Pratimo nėra kataloge")),
            "too many sets" => (
                new { name = "Jėga A", exercises = new[] { Entry(Squat, new { sets = 11, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m }) } },
                new Error(0, Squat, "Serijų skaičius 11 viršija 10 ribą")),
            _ => throw new ArgumentOutOfRangeException(nameof(invalid), invalid, null),
        };
        var (request, expected) = invalidCase;
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/programs", request, Ct);

        Assert.Equal([expected], await ErrorsOfAsync(response));
        Assert.Equal(0, await CountProgramsAsync(gym.Id));
    }

    // --- Who may create and list ---

    [Fact]
    public async Task Create_ByOwnerWhoIsAlsoCoach_Returns201()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddRoleAsync(gym.Owner, Roles.Coach);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/programs", new { name = "Jėga A", exercises = new[] { Entry(Squat, SquatParameters()) } }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single((await owner.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("client")]
    [InlineData("platform-admin")]
    public async Task CreateAndList_ByOwnerWithoutCoachRoleClientOrAdmin_Return403(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var caller = callerRole == Roles.PlatformAdmin
            ? await factory.CreateClientForAdminAsync()
            : await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var created = await caller.PostAsJsonAsync("/programs", new { name = "Jėga A", exercises = new[] { Entry(Squat, SquatParameters()) } }, Ct);
        var listed = await caller.GetAsync("/programs", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, created.StatusCode);
        Assert.Equal("application/problem+json", created.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, listed.StatusCode);
        Assert.Equal(0, await CountProgramsAsync(gym.Id));
    }

    [Fact]
    public async Task CreateAndList_WithoutToken_Return401()
    {
        var anonymous = factory.CreateClient();

        var created = await anonymous.PostAsJsonAsync("/programs", new { name = "Jėga A", exercises = new[] { Entry(Squat, SquatParameters()) } }, Ct);
        var listed = await anonymous.GetAsync("/programs", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, created.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listed.StatusCode);
    }

    // --- Visibility ---

    [Fact]
    public async Task List_ShowsOnlyTheCallersOwnPrograms_NotAnotherCoachsInTheSameGym()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var otherCoach = await factory.CreateClientForAsync(await factory.AddCoachAsync(gym));
        var older = await CreateAsync(coach, "Jėga A", Entry(Squat, SquatParameters()));
        await CreateAsync(otherCoach, "Kito trenerio", Entry(Squat, SquatParameters()));
        var newer = await CreateAsync(coach, "Jėga B", Entry(Bench, SquatParameters()));

        var listed = (await coach.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!;

        Assert.Equal([newer.Id, older.Id], listed.Select(p => p.Id));
    }

    [Fact]
    public async Task List_NeverShowsAnotherGymsPrograms()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var coachA = await factory.CreateClientForAsync(gymA.Coach);
        var coachB = await factory.CreateClientForAsync(gymB.Coach);
        var programA = await CreateAsync(coachA, "Salė A", Entry(Squat, SquatParameters()));
        await CreateAsync(coachB, "Salė B", Entry(Squat, SquatParameters()));

        var listed = (await coachA.GetFromJsonAsync<ProgramItem[]>("/programs", Ct))!;

        Assert.Equal([programA.Id], listed.Select(p => p.Id));
        Assert.Equal(1, await CountProgramsAsync(gymB.Id));
    }

    private static object SquatParameters() => new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m };

    private static object Entry(Guid exerciseId, object parameters) => new { exerciseId, schemeKey = DoubleProgression, parameters };

    private static async Task<ProgramItem> CreateAsync(HttpClient coach, string name, params object[] exercises)
    {
        var response = await coach.PostAsJsonAsync("/programs", new { name, exercises }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProgramItem>(Ct))!;
    }

    private static async Task<Error[]> ErrorsOfAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<ProblemWithErrors>(Ct))!.Errors;
    }

    private async Task<int> CountProgramsAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Programs.IgnoreQueryFilters().CountAsync(p => p.TenantId == gymId, Ct);
    }

    private sealed record ProgramItem(Guid Id, string Name, DateTimeOffset CreatedAt, ProgramExerciseItem[] Exercises);

    private sealed record ProgramExerciseItem(Guid ExerciseId, string ExerciseName, string SchemeKey, Parameters Parameters);

    private sealed record Parameters(
        int Sets, int MinReps, int MaxReps, decimal StartingWeight, decimal Increment, decimal DeloadPercentage, int FailureLimit);

    private sealed record Error(int? ExerciseIndex, Guid? ExerciseId, string Message);

    private sealed record ProblemWithErrors(int Status, Error[] Errors);
}
