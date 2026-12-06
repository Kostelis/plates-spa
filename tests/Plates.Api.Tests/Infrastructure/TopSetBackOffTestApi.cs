using System.Net;
using System.Net.Http.Json;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// Program creation with any scheme key, for the section 4 scheme tests (slice 18). <see cref="ProgressTestApi.CreateProgramAsync"/>
/// always sends double progression and stays as it is.
/// </summary>
public static class TopSetBackOffTestApi
{
    public const string TopSetBackOff = "top-set-back-off";

    /// <summary>The section 4 bench press: only the required fields, the rest left to the defaults.</summary>
    public static readonly object TopSetBenchParameters = new { startingWeight = 100m, increment = 5m };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> PostProgramAsync(
        this HttpClient coach, params (Guid ExerciseId, string SchemeKey, object Parameters)[] exercises) =>
        coach.PostAsJsonAsync("/programs", new
        {
            name = ProgressTestApi.ProgramName,
            exercises = exercises.Select(e => new { exerciseId = e.ExerciseId, schemeKey = e.SchemeKey, parameters = e.Parameters }),
        }, Ct);

    public static async Task<Guid> CreateProgramWithSchemesAsync(
        this HttpClient coach, params (Guid ExerciseId, string SchemeKey, object Parameters)[] exercises)
    {
        var response = await coach.PostProgramAsync(exercises);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedProgram>(Ct))!.Id;
    }

    private sealed record CreatedProgram(Guid Id);
}
