using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary><c>GET /gym</c>: the owner's view of their Gym's Plan and client usage.</summary>
[Collection(ApiCollection.Name)]
public class GymUsageTests(PlatesApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetGym_ByOwner_ReturnsNamePlanLimitAndUsage()
    {
        using var _ = factory.Clock.Freeze(out var now);
        var gym = await factory.SeedGymAsync();
        await factory.AddClientAsync(gym);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id, i => i.ExpiresAt = now);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id, i => i.Status = InvitationStatus.Revoked);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id, i => i.Status = InvitationStatus.Accepted);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var usage = await owner.GetFromJsonAsync<GymUsage>("/gym", Ct);

        Assert.Equal(new GymUsage(gym.Id, gym.Name, "UpTo5Clients", 5, 2, 2, 4), usage);
    }

    [Fact]
    public async Task GetGym_OnUnlimitedPlan_ClientLimitIsNull()
    {
        var gym = await factory.SeedGymAsync();
        await using (var db = factory.CreateDbContext(GymContext.Anonymous))
        {
            await db.Gyms.Where(g => g.Id == gym.Id).ExecuteUpdateAsync(g => g.SetProperty(x => x.Plan, Plan.Unlimited), Ct);
        }

        var owner = await factory.CreateClientForAsync(gym.Owner);

        var usage = await owner.GetFromJsonAsync<GymUsage>("/gym", Ct);

        Assert.Equal(new GymUsage(gym.Id, gym.Name, "Unlimited", null, 1, 0, 1), usage);
    }

    [Theory]
    [InlineData("coach")]
    [InlineData("client")]
    [InlineData("platform-admin")]
    public async Task GetGym_ByCoachClientOrAdmin_Returns403(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var caller = callerRole == Roles.PlatformAdmin
            ? await factory.CreateClientForAdminAsync()
            : await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await caller.GetAsync("/gym", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetGym_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/gym", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetGym_CountsOnlyCallersGym()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        await factory.AddClientAsync(gymB);
        await factory.SeedInvitationAsync(gymB.Id, [Roles.Client], gymB.Coach.Id);
        await factory.SeedInvitationAsync(gymA.Id, [Roles.Client], gymA.Coach.Id);
        var ownerA = await factory.CreateClientForAsync(gymA.Owner);

        var usage = await ownerA.GetFromJsonAsync<GymUsage>("/gym", Ct);

        Assert.Equal(new GymUsage(gymA.Id, gymA.Name, "UpTo5Clients", 5, 1, 1, 2), usage);
    }

    private sealed record GymUsage(
        Guid Id, string Name, string Plan, int? ClientLimit, int ClientUsers, int PendingClientInvitations, int ClientCount);
}
