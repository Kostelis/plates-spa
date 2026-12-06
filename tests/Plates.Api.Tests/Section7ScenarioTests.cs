using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;
using Plates.Engine;
using static Plates.Api.Tests.Infrastructure.ProgressTestApi;

namespace Plates.Api.Tests;

/// <summary>
/// The design document's section 7 demonstration, end to end through the API (spec, Testing Decisions): every state comes
/// from the endpoints (create, assign, submit), none is written directly, so step 5's demo seeding can follow the same path.
/// </summary>
[Collection(ApiCollection.Name)]
public class Section7ScenarioTests(PlatesApiFactory factory)
{
    private static readonly Guid Squat = CatalogueExercises.Squat;
    private static readonly Guid Bench = CatalogueExercises.BenchPress;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Section7Scenario_TheClientLogsAWorkout_TheCoachSeesBothDecisions_A1000KgSetIsRejected()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var client = await factory.CreateClientForAsync(gym.Client);
        var programId = await coach.CreateProgramAsync((Squat, SquatParameters), (Bench, BenchParameters));
        await coach.AssignAsync(gym.Client.Id, programId);

        // The earlier workout, yesterday: squat 60 × 7, 6, 6 → Record 74,0; bench 47,5 × 7, 5, 4 → Failure, counter 1, Record 58,6.
        var earlier = await factory.SubmitSucceedsAtAsync(client, TimeSpan.FromSeconds(-20), DateTimeOffset.UtcNow.AddDays(-1),
            (Squat, Sets(60m, 7, 6, 6)),
            (Bench, Sets(47.5m, 7, 5, 4)));
        Assert.Equal(
            [
                new OutcomeItem(Squat, "Pritūpimas", 60m, "Hold", HoldReason, 0, 74.0m),
                new OutcomeItem(Bench, "Spaudimas gulint", 47.5m, "Failure", FailureReason, 1, 58.6m),
            ],
            earlier.Exercises);

        // The client sees the Targets 60 kg and 47,5 kg.
        var targets = (await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
        Assert.Equal([(Squat, 60m), (Bench, 47.5m)], targets.Select(t => (t.ExerciseId, t.Target)));

        // Today: squat 60 × 8, 8, 8 → 65 kg Increase, Record 76,0; bench 47,5 × 7, 5, 4 → 42,5 kg Deload.
        var today = await factory.SubmitSucceedsAtAsync(client, TimeSpan.FromSeconds(-10), null,
            (Squat, Sets(60m, 8, 8, 8)),
            (Bench, Sets(47.5m, 7, 5, 4)));
        OutcomeItem[] todaysOutcomes =
        [
            new(Squat, "Pritūpimas", 65m, "Increase", IncreaseReason, 0, 76.0m),
            new(Bench, "Spaudimas gulint", 42.5m, "Deload", DeloadReason, 0, 58.6m),
        ];
        Assert.Equal(todaysOutcomes, today.Exercises);

        // The coach sees both decisions with reasons, newest first, and a Stuck count of 1 (bench, Deload).
        var decisions = await coach.DecisionsAsync(gym.Client.Id);
        Assert.Equal([today.WorkoutId, earlier.WorkoutId], decisions.Select(w => w.WorkoutId));
        Assert.Equal(todaysOutcomes, decisions[0].Exercises);
        Assert.Equal(earlier.Exercises, decisions[1].Exercises);
        Assert.Equal(
            [new ClientSummaryItem(gym.Client.Id, gym.Client.DisplayName, programId, ProgramName, 1)],
            await coach.ClientsAsync());

        // A workout with a 1000 kg set is rejected with the engine's rule 1 error and changes nothing.
        var rejected = await client.PostWorkoutAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, (Squat, [(1000m, 8), (65m, 8), (65m, 8)]));

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        using var body = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync(Ct));
        var errors = body.RootElement.GetProperty("errors").Deserialize<ErrorItem[]>(JsonSerializerOptions.Web);
        Assert.Equal(EngineErrorsFor(targets, Squat, [(1000m, 8), (65m, 8), (65m, 8)]), errors);

        var targetsAfter = (await client.GetFromJsonAsync<TargetItem[]>("/me/targets", Ct))!;
        Assert.Equal([(Squat, 65m, (decimal?)76.0m), (Bench, 42.5m, (decimal?)58.6m)], targetsAfter.Select(t => (t.ExerciseId, t.Target, t.Record)));
        Assert.Equal(2, await factory.CountWorkoutsAsync(gym.Client.Id));
        Assert.Equal([today.WorkoutId, earlier.WorkoutId], (await coach.DecisionsAsync(gym.Client.Id)).Select(w => w.WorkoutId));
        Assert.Equal(1, await coach.StuckOfAsync(gym.Client.Id));
    }

    /// <summary>
    /// The errors the engine's rule 1 check (<see cref="WorkoutValidator"/>) gives for these sets against the client's
    /// program as <c>GET /me/targets</c> shows it, so the test asserts the engine's own text, not a typed copy.
    /// </summary>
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
