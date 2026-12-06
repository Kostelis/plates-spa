using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// Programs, assignment and workouts through the API, for the slice 16 tests (coach views, the section 7 scenario,
/// the workout response shape). Every workout is submitted with the test clock frozen at its own instant, so two
/// workouts of one test never share a SubmittedAt.
/// </summary>
public static class ProgressTestApi
{
    public const string DoubleProgression = "double-progression";
    public const string ProgramName = "Jėga A";

    public const string IncreaseReason = "Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.";
    public const string HoldReason = "Ne visose serijose pasiektas maksimumas – svoris nekeičiamas.";
    public const string FailureReason = "Ne visose serijose pasiektas minimumas – svoris nekeičiamas.";
    public const string DeloadReason = "Pasiekta nesėkmių riba – svoris mažinamas.";
    public const string LimitReason = "Pasiekta 500 kg riba – automatinė progresija sustabdyta, sprendžia treneris.";

    /// <summary>The section 3 squat: 3 × 5–8, Increment 5 kg, starting at 60 kg.</summary>
    public static readonly object SquatParameters = new { sets = 3, minReps = 5, maxReps = 8, startingWeight = 60m, increment = 5m };

    /// <summary>The section 3 bench press: 3 × 6–10, Increment 2,5 kg, starting at 47,5 kg.</summary>
    public static readonly object BenchParameters = new { sets = 3, minReps = 6, maxReps = 10, startingWeight = 47.5m, increment = 2.5m };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>3 × 5–8, Increment 5 kg, starting at the given weight.</summary>
    public static object StartingAt(decimal startingWeight) =>
        new { sets = 3, minReps = 5, maxReps = 8, startingWeight, increment = 5m };

    /// <summary>Three sets of the given weight and reps.</summary>
    public static (decimal Kg, int Reps)[] Sets(decimal kg, int first, int second, int third) =>
        [(kg, first), (kg, second), (kg, third)];

    public static async Task<Guid> CreateProgramAsync(this HttpClient coach, params (Guid ExerciseId, object Parameters)[] exercises)
    {
        var response = await coach.PostAsJsonAsync("/programs", new
        {
            name = ProgramName,
            exercises = exercises.Select(e => new { exerciseId = e.ExerciseId, schemeKey = DoubleProgression, parameters = e.Parameters }),
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedProgram>(Ct))!.Id;
    }

    public static async Task AssignAsync(this HttpClient coach, Guid clientId, Guid programId) =>
        Assert.Equal(HttpStatusCode.NoContent,
            (await coach.PutAsJsonAsync($"/clients/{clientId}/program", new { programId }, Ct)).StatusCode);

    public static Task<HttpResponseMessage> PostWorkoutAsync(
        this HttpClient caller, Guid workoutId, DateTimeOffset date, params (Guid ExerciseId, (decimal Kg, int Reps)[] Sets)[] exercises) =>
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

    /// <summary>
    /// Submits a new workout with the test clock frozen at the real time plus <paramref name="clockOffset"/>, so its
    /// SubmittedAt is that instant; the workout's date is <paramref name="date"/>, or that instant when null. Give every
    /// submit of a test its own offset, whole seconds apart, later submits a later offset.
    /// </summary>
    public static async Task<(HttpResponseMessage Response, DateTimeOffset SubmittedAt)> SubmitAtAsync(
        this PlatesApiFactory factory, HttpClient caller, TimeSpan clockOffset, DateTimeOffset? date,
        params (Guid ExerciseId, (decimal Kg, int Reps)[] Sets)[] exercises)
    {
        using var _ = factory.Clock.Freeze(clockOffset, out var frozenAt);
        var response = await caller.PostWorkoutAsync(Guid.NewGuid(), date ?? frozenAt, exercises);
        return (response, frozenAt);
    }

    /// <summary><see cref="SubmitAtAsync"/> that must save the workout (201); returns its result.</summary>
    public static async Task<WorkoutItem> SubmitSucceedsAtAsync(
        this PlatesApiFactory factory, HttpClient caller, TimeSpan clockOffset, DateTimeOffset? date,
        params (Guid ExerciseId, (decimal Kg, int Reps)[] Sets)[] exercises)
    {
        var (response, _) = await factory.SubmitAtAsync(caller, clockOffset, date, exercises);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<WorkoutItem>(Ct))!;
    }

    public static async Task<ClientSummaryItem[]> ClientsAsync(this HttpClient coach)
    {
        var response = await coach.GetAsync("/clients", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ClientSummaryItem[]>(Ct))!;
    }

    public static async Task<WorkoutItem[]> DecisionsAsync(this HttpClient coach, Guid clientId)
    {
        var response = await coach.GetAsync($"/clients/{clientId}/decisions", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<WorkoutItem[]>(Ct))!;
    }

    /// <summary>The Stuck count of one client in the coach's list.</summary>
    public static async Task<int> StuckOfAsync(this HttpClient coach, Guid clientId) =>
        Assert.Single(await coach.ClientsAsync(), c => c.ClientId == clientId).Stuck;

    /// <summary>Makes a seeded user the client of another coach, directly in the database (no endpoint moves clients).</summary>
    public static async Task SetCoachAsync(this PlatesApiFactory factory, Guid clientId, Guid coachId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var client = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == clientId, Ct);
        client.CoachId = coachId;
        await db.SaveChangesAsync(Ct);
    }

    public static async Task<int> CountWorkoutsAsync(this PlatesApiFactory factory, Guid clientId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Workouts.IgnoreQueryFilters().CountAsync(w => w.ClientId == clientId, Ct);
    }

    private sealed record CreatedProgram(Guid Id);
}

/// <summary>One row of <c>GET /clients</c>.</summary>
public sealed record ClientSummaryItem(Guid ClientId, string DisplayName, Guid? ActiveProgramId, string? ActiveProgramName, int Stuck);

/// <summary>A workout as <c>POST /workouts</c> and <c>GET /clients/{id}/decisions</c> return it.</summary>
public sealed record WorkoutItem(Guid WorkoutId, DateOnly Date, OutcomeItem[] Exercises);

public sealed record OutcomeItem(
    Guid ExerciseId, string ExerciseName, decimal Target, string Code, string Reason, int FailureCount, decimal? Record);

/// <summary>One item of a 400's <c>errors</c> list from the engine.</summary>
public sealed record ErrorItem(Guid? ExerciseId, int? SetNumber, string Message);

/// <summary>One row of <c>GET /me/targets</c>, with the scheme parameters as stored.</summary>
public sealed record TargetItem(Guid ExerciseId, string ExerciseName, string SchemeKey, int Sets, System.Text.Json.JsonElement Parameters, decimal Target, decimal? Record);
