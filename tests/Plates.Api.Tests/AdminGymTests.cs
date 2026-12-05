using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

[Collection(ApiCollection.Name)]
public class AdminGymTests(PlatesApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- POST /admin/gyms ---

    [Fact]
    public async Task CreateGym_ReturnsTheGymOnThe5ClientPlanAndTheOwnerInvitationLink()
    {
        var admin = await factory.CreateClientForAdminAsync();
        var name = $"New gym {Guid.NewGuid():N}";

        var response = await admin.PostAsJsonAsync("/admin/gyms", new { name, alsoCoach = false }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreateGymResponse>(Ct);
        Assert.Null(response.Headers.Location); // no single-Gym endpoint to point to
        Assert.Equal(new AdminGym(created!.Gym.Id, name, "UpTo5Clients", 5, 0), created.Gym);
        Assert.Equal(["owner"], created.OwnerInvitation.Roles);
        Assert.Matches("^http://localhost:4200/invite/[A-Za-z0-9_-]{43}$", created.OwnerInvitation.Link);
    }

    [Fact]
    public async Task CreateGym_StoresAPendingOwnerInvitationInTheNewGym_ExpiringIn7Days()
    {
        var admin = await factory.CreateClientForAdminAsync(); // logged in before the clock is frozen
        var otherGym = await factory.SeedGymAsync();
        using var frozen = factory.Clock.Freeze(out var now);

        var response = await admin.PostAsJsonAsync("/admin/gyms", new { name = "Invitation gym", alsoCoach = false }, Ct);

        var created = await response.Content.ReadFromJsonAsync<CreateGymResponse>(Ct);
        var token = created!.OwnerInvitation.Link.Split('/')[^1];
        Assert.Equal(now.AddDays(7), created.OwnerInvitation.ExpiresAt);

        // Written into the new Gym: visible through the new Gym's filter...
        await using var newGymDb = factory.CreateDbContext(OwnerContext(created.Gym.Id));
        var invitation = await newGymDb.Invitations.SingleAsync(Ct);
        Assert.Equal(created.OwnerInvitation.Id, invitation.Id);
        Assert.Equal(created.Gym.Id, invitation.TenantId);
        Assert.Equal(["owner"], invitation.Roles);
        Assert.Null(invitation.InvitedById);
        Assert.Equal(now, invitation.CreatedAt);
        Assert.Equal(now.AddDays(7), invitation.ExpiresAt);
        Assert.Equal(InvitationStatus.Pending, invitation.Status);
        // ...storing only the SHA-256 hash of the link's token.
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token))), invitation.TokenHash);
        Assert.DoesNotContain(token, invitation.TokenHash);

        // ...and invisible through another Gym's filter.
        await using var otherGymDb = factory.CreateDbContext(OwnerContext(otherGym.Id));
        Assert.False(await otherGymDb.Invitations.AnyAsync(i => i.Id == invitation.Id, Ct));
    }

    [Fact]
    public async Task CreateGym_WithAlsoCoach_GivesTheInvitationOwnerAndCoachRoles()
    {
        var admin = await factory.CreateClientForAdminAsync();

        var response = await admin.PostAsJsonAsync("/admin/gyms", new { name = "Self-employed coach", alsoCoach = true }, Ct);

        var created = await response.Content.ReadFromJsonAsync<CreateGymResponse>(Ct);
        Assert.Equal(["coach", "owner"], created!.OwnerInvitation.Roles);
        await using var db = factory.CreateDbContext(OwnerContext(created.Gym.Id));
        Assert.Equal(["coach", "owner"], (await db.Invitations.SingleAsync(Ct)).Roles.Order());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task CreateGym_WithEmptyName_Returns400(string? name)
    {
        var admin = await factory.CreateClientForAdminAsync();
        var gymCountBefore = await CountGymsAsync();

        var response = await admin.PostAsJsonAsync("/admin/gyms", new { name, alsoCoach = false }, Ct);

        await AssertNameErrorAsync(response, "Įveskite sporto salės pavadinimą");
        Assert.Equal(gymCountBefore, await CountGymsAsync());
    }

    [Fact]
    public async Task CreateGym_WithNameLongerThan200Characters_Returns400()
    {
        var admin = await factory.CreateClientForAdminAsync();
        var gymCountBefore = await CountGymsAsync();

        var response = await admin.PostAsJsonAsync("/admin/gyms", new { name = new string('a', 201), alsoCoach = false }, Ct);

        await AssertNameErrorAsync(response, "Sporto salės pavadinimas negali būti ilgesnis nei 200 simbolių");
        Assert.Equal(gymCountBefore, await CountGymsAsync());
    }

    [Fact]
    public async Task CreateGym_WithNameOf200CharactersAfterTrimming_IsAccepted()
    {
        var admin = await factory.CreateClientForAdminAsync();
        var name = new string('a', 200);

        var response = await admin.PostAsJsonAsync("/admin/gyms", new { name = $"  {name}  ", alsoCoach = false }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreateGymResponse>(Ct);
        Assert.Equal(name, created!.Gym.Name);
    }

    // --- GET /admin/gyms ---

    [Fact]
    public async Task ListGyms_ShowsEveryGymWithItsPlanLimitAndClientCount()
    {
        // The count reads users of every Gym past the gym filter (the administrator has no Gym).
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        await factory.AddClientAsync(gymB);
        await factory.AddClientAsync(gymB);
        await using (var db = factory.CreateDbContext(GymContext.Anonymous))
        {
            await db.Gyms.Where(g => g.Id == gymB.Id).ExecuteUpdateAsync(g => g.SetProperty(x => x.Plan, Plan.Unlimited), Ct);
        }

        var admin = await factory.CreateClientForAdminAsync();

        var gyms = (await admin.GetFromJsonAsync<AdminGym[]>("/admin/gyms", Ct))!;

        Assert.Contains(new AdminGym(gymA.Id, gymA.Name, "UpTo5Clients", 5, 1), gyms);
        Assert.Contains(new AdminGym(gymB.Id, gymB.Name, "Unlimited", null, 3), gyms);
    }

    /// <summary>The same count as the owner's <c>GET /gym</c> and the client limit check: client users plus pending client Invitations.</summary>
    [Fact]
    public async Task ListGyms_ClientCountIncludesPendingClientInvitations_AndEqualsGetGym()
    {
        using var _ = factory.Clock.Freeze(out var now);
        var gym = await factory.SeedGymAsync();
        await factory.AddClientAsync(gym);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id, i => i.ExpiresAt = now);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id, i => i.Status = InvitationStatus.Revoked);
        var admin = await factory.CreateClientForAdminAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var gyms = await admin.GetFromJsonAsync<AdminGym[]>("/admin/gyms", Ct);
        var changed = await admin.PutAsJsonAsync($"/admin/gyms/{gym.Id}/plan", new { plan = "UpTo30Clients" }, Ct);
        var usage = await owner.GetFromJsonAsync<GymClientCount>("/gym", Ct);

        Assert.Contains(new AdminGym(gym.Id, gym.Name, "UpTo5Clients", 5, 4), gyms!);
        Assert.Equal(new AdminGym(gym.Id, gym.Name, "UpTo30Clients", 30, 4), await changed.Content.ReadFromJsonAsync<AdminGym>(Ct));
        Assert.Equal(4, usage!.ClientCount);
    }

    // --- PUT /admin/gyms/{id}/plan ---

    [Fact]
    public async Task ChangePlan_ChangesTheGymsPlan()
    {
        var gym = await factory.SeedGymAsync();
        var admin = await factory.CreateClientForAdminAsync();

        var response = await admin.PutAsJsonAsync($"/admin/gyms/{gym.Id}/plan", new { plan = "UpTo30Clients" }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new AdminGym(gym.Id, gym.Name, "UpTo30Clients", 30, 1), await response.Content.ReadFromJsonAsync<AdminGym>(Ct));
        var gyms = await admin.GetFromJsonAsync<AdminGym[]>("/admin/gyms", Ct);
        Assert.Contains(new AdminGym(gym.Id, gym.Name, "UpTo30Clients", 30, 1), gyms!);
    }

    [Fact]
    public async Task ChangePlan_ForUnknownGym_Returns404()
    {
        var admin = await factory.CreateClientForAdminAsync();

        var response = await admin.PutAsJsonAsync($"/admin/gyms/{Guid.NewGuid()}/plan", new { plan = "Unlimited" }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal("Sporto salė nerasta", problem!.Detail);
    }

    [Theory]
    [InlineData("Gold")]
    [InlineData("unlimited")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData(null)]
    public async Task ChangePlan_WithUnknownOrMissingPlan_Returns400(string? plan)
    {
        var gym = await factory.SeedGymAsync();
        var admin = await factory.CreateClientForAdminAsync();

        var response = await admin.PutAsJsonAsync($"/admin/gyms/{gym.Id}/plan", new { plan }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
        Assert.Equal(["Pasirinkite planą"], problem!.Errors["plan"]);
        Assert.Equal(Plan.UpTo5Clients, await GetPlanAsync(gym.Id));
    }

    // --- Access: platform administrator only ---

    public static TheoryData<string, string> GymRolesAndEndpoints()
    {
        var data = new TheoryData<string, string>();
        foreach (var role in new[] { Roles.Owner, Roles.Coach, Roles.Client })
        {
            foreach (var endpoint in new[] { "list", "create", "change-plan" })
            {
                data.Add(role, endpoint);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(GymRolesAndEndpoints))]
    public async Task AdminEndpoints_ForGymRoles_Return403(string role, string endpoint)
    {
        var gym = await factory.SeedGymAsync();
        var client = await factory.CreateClientForAsync(gym.UserInRole(role));
        var gymCountBefore = await CountGymsAsync();

        var response = await SendAsync(client, endpoint, gym.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Plan.UpTo5Clients, await GetPlanAsync(gym.Id));
        Assert.Equal(gymCountBefore, await CountGymsAsync());
    }

    [Theory]
    [InlineData("list")]
    [InlineData("create")]
    [InlineData("change-plan")]
    public async Task AdminEndpoints_WithoutToken_Return401(string endpoint)
    {
        var gym = await factory.SeedGymAsync();

        var response = await SendAsync(factory.CreateClient(), endpoint, gym.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(Plan.UpTo5Clients, await GetPlanAsync(gym.Id));
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string endpoint, Guid gymId) => endpoint switch
    {
        "list" => client.GetAsync("/admin/gyms", Ct),
        "create" => client.PostAsJsonAsync("/admin/gyms", new { name = "Forbidden gym", alsoCoach = false }, Ct),
        "change-plan" => client.PutAsJsonAsync($"/admin/gyms/{gymId}/plan", new { plan = "Unlimited" }, Ct),
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
    };

    private static async Task AssertNameErrorAsync(HttpResponseMessage response, string expectedError)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
        Assert.Equal([expectedError], problem!.Errors["name"]);
    }

    private static GymContext OwnerContext(Guid gymId) =>
        new(Guid.NewGuid(), "Owner", new HashSet<string> { Roles.Owner }, gymId);

    private async Task<Plan> GetPlanAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Gyms.Where(g => g.Id == gymId).Select(g => g.Plan).SingleAsync(Ct);
    }

    private async Task<int> CountGymsAsync()
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Gyms.CountAsync(Ct);
    }

    private sealed record AdminGym(Guid Id, string Name, string Plan, int? ClientLimit, int ClientCount);

    private sealed record GymClientCount(int ClientCount);

    private sealed record InvitationLink(Guid Id, string[] Roles, DateTimeOffset ExpiresAt, string Link);

    private sealed record CreateGymResponse(AdminGym Gym, InvitationLink OwnerInvitation);
}
