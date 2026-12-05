using System.Net;
using System.Net.Http.Json;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary><c>GET /exercises</c>: the global Catalogue, the same for every Gym.</summary>
[Collection(ApiCollection.Name)]
public class ExerciseCatalogueTests(PlatesApiFactory factory)
{
    /// <summary>The seeded Catalogue in Lithuanian alphabetical order, with the fixed IDs later slices and the demo data use.</summary>
    private static readonly CatalogueExercise[] Seeded =
    [
        new(Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a03"), "Mirties trauka"),
        new(Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a06"), "Priekinis pritūpimas"),
        new(Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a01"), "Pritūpimas"),
        new(Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a02"), "Spaudimas gulint"),
        new(Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a04"), "Spaudimas stovint"),
        new(Guid.Parse("b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a05"), "Štangos trauka pasilenkus"),
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("owner")]
    [InlineData("coach")]
    [InlineData("client")]
    public async Task GetExercises_ByAnyGymUser_ReturnsTheSeededCatalogueInLithuanianOrder(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var caller = await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var exercises = await caller.GetFromJsonAsync<CatalogueExercise[]>("/exercises", Ct);

        Assert.Equal(Seeded, exercises);
    }

    [Fact]
    public async Task GetExercises_IsTheSameForEveryGym()
    {
        var coachA = await factory.CreateClientForAsync((await factory.SeedGymAsync()).Coach);
        var coachB = await factory.CreateClientForAsync((await factory.SeedGymAsync()).Coach);

        var exercisesA = await coachA.GetFromJsonAsync<CatalogueExercise[]>("/exercises", Ct);
        var exercisesB = await coachB.GetFromJsonAsync<CatalogueExercise[]>("/exercises", Ct);

        Assert.Equal(Seeded, exercisesA);
        Assert.Equal(Seeded, exercisesB);
    }

    [Fact]
    public async Task GetExercises_ByAdmin_Returns403()
    {
        var admin = await factory.CreateClientForAdminAsync();

        var response = await admin.GetAsync("/exercises", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetExercises_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/exercises", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed record CatalogueExercise(Guid Id, string Name);
}
