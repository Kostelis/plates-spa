using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>Coaches invite clients through <c>POST /invitations</c>, within the Gym's Plan client limit.</summary>
[Collection(ApiCollection.Name)]
public class ClientInvitationTests(PlatesApiFactory factory)
{
    private const string LimitOf5 = "Pasiekta plano klientų riba (5). Norėdami pakviesti daugiau klientų, pakeiskite planą.";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- End to end ---

    [Fact]
    public async Task CoachInvitesClient_ClientAcceptsAndLogsIn_AndMeShowsThatCoach()
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var invited = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        var link = (await invited.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;

        var email = $"client-{Guid.NewGuid():N}@plates.test";
        var accepted = await factory.CreateClient().PostAsJsonAsync(
            $"/invitations/{TokenOf(link)}/accept", new { name = "Client Rūta", email, password = "Ruta-password" }, Ct);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var client = await factory.CreateClientForAsync(new SeededUser(Guid.Empty, email, "Ruta-password", "Client Rūta", Roles.Client));

        var me = (await client.GetFromJsonAsync<Me>("/me", Ct))!;
        Assert.Equal(["client"], me.Roles);
        Assert.Equal(new MeGym(gym.Id, gym.Name), me.Gym);
        Assert.Equal(new MeCoach(gym.Coach.Id, gym.Coach.DisplayName), me.Coach);
    }

    // --- Who may invite a client ---

    [Theory]
    [InlineData("coach")]
    [InlineData("owner who is also coach")]
    public async Task Create_ClientRole_ByCoachOrOwnerWhoIsAlsoCoach_Returns201_WithCallerAsInviter(string caller)
    {
        var (gymId, inviter) = caller == "coach"
            ? await SeededCoachAsync()
            : await OwnerWhoIsAlsoCoachAsync();
        using var _ = factory.Clock.Freeze(out var now);

        var response = await inviter.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        Assert.Equal(["client"], link.Roles);
        var inviterId = (await inviter.GetFromJsonAsync<Me>("/me", Ct))!.UserId;
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var stored = await db.Invitations.IgnoreQueryFilters().SingleAsync(i => i.Id == link.Id, Ct);
        Assert.Equal(gymId, stored.TenantId);
        Assert.Equal(["client"], stored.Roles);
        Assert.Equal(inviterId, stored.InvitedById);
        Assert.Equal(InvitationStatus.Pending, stored.Status);
        Assert.Equal(now.AddDays(7), stored.ExpiresAt);
    }

    /// <summary>Replaces the former 403 test (step 7 slice 02, author's consent 2026-12-08): the owner now invites clients for a chosen coach.</summary>
    [Fact]
    public async Task Create_ClientRole_ByOwnerWithoutCoachRole_WithoutCoachId_Returns400()
    {
        var gym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
        Assert.Equal(["Pasirinkite trenerį"], problem!.Errors["coachId"]);
        Assert.Equal(0, await CountInvitationsAsync(gym.Id));
    }

    [Fact]
    public async Task Create_ClientRole_ByClient_Returns403()
    {
        var gym = await factory.SeedGymAsync();
        var client = await factory.CreateClientForAsync(gym.Client);

        var response = await client.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, await CountInvitationsAsync(gym.Id));
    }

    // --- The client limit ---

    [Fact]
    public async Task Create_Client_With3ClientUsersAnd2PendingClientInvitations_Returns400WithLimitError_AndStoresNothing()
    {
        var gym = await SeedFullGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, LimitOf5);
        Assert.Equal(2, await CountInvitationsAsync(gym.Id));
    }

    [Fact]
    public async Task Create_Client_AtTheLimit_AfterOwnerRevokesOnePendingClientInvitation_Succeeds()
    {
        var gym = await SeedFullGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);
        var coach = await factory.CreateClientForAsync(gym.Coach);
        var pending = await owner.GetFromJsonAsync<ListedInvitation[]>("/invitations", Ct);

        var revoked = await owner.DeleteAsync($"/invitations/{pending![0].Id}", Ct);
        var response = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("accepted")]
    public async Task Create_Client_ExpiredRevokedOrAcceptedClientInvitationsDoNotCount(string state)
    {
        using var _ = factory.Clock.Freeze(out var now);
        var gym = await factory.SeedGymAsync();
        await factory.AddClientAsync(gym);
        await factory.AddClientAsync(gym);
        await SeedClientInvitationsAsync(gym, 1);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id, state switch
        {
            // Expired from the moment now >= ExpiresAt.
            "expired" => i => i.ExpiresAt = now,
            "revoked" => i => i.Status = InvitationStatus.Revoked,
            _ => i => i.Status = InvitationStatus.Accepted,
        });
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_Client_PendingCoachInvitationsDoNotCount()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddClientAsync(gym);
        await factory.AddClientAsync(gym);
        await SeedClientInvitationsAsync(gym, 1);
        for (var n = 0; n < 3; n++)
        {
            await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        }

        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_Coach_WhenClientLimitIsReached_Succeeds()
    {
        var gym = await SeedFullGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "coach" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_Client_OnUnlimitedPlan_IsNeverRefused()
    {
        var gym = await factory.SeedGymAsync();
        await SetPlanAsync(gym.Id, Plan.Unlimited);
        for (var n = 0; n < 5; n++)
        {
            await factory.AddClientAsync(gym);
        }

        await SeedClientInvitationsAsync(gym, 2);
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_Client_On30ClientPlan_LimitErrorNames30()
    {
        var gym = await factory.SeedGymAsync();
        await SetPlanAsync(gym.Id, Plan.UpTo30Clients);
        await SeedClientInvitationsAsync(gym, 29);
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest,
            "Pasiekta plano klientų riba (30). Norėdami pakviesti daugiau klientų, pakeiskite planą.");
    }

    /// <summary>The check and the insert run in one transaction that locks the Gym row, so only one request gets the last place.</summary>
    [Fact]
    public async Task Create_Client_Concurrently_OnlyOneTakesTheLastPlace()
    {
        var gym = await factory.SeedGymAsync();
        await SeedClientInvitationsAsync(gym, 3);
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct)));

        Assert.DoesNotContain(responses, r => r.StatusCode == HttpStatusCode.InternalServerError);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await AssertProblemAsync(refused, HttpStatusCode.BadRequest, LimitOf5);
        }

        Assert.Equal(4, await CountInvitationsAsync(gym.Id));
    }

    [Fact]
    public async Task AdminLowersPlanFrom30To5_With7Clients_AllStillLogInAndSeeMe_NextClientInvitationRefused_UsageShows7Of5()
    {
        var gym = await factory.SeedGymAsync();
        var admin = await factory.CreateClientForAdminAsync();
        var raised = await admin.PutAsJsonAsync($"/admin/gyms/{gym.Id}/plan", new { plan = "UpTo30Clients" }, Ct);
        Assert.Equal(HttpStatusCode.OK, raised.StatusCode);
        var clients = new List<SeededUser> { gym.Client };
        for (var n = 0; n < 6; n++)
        {
            clients.Add(await factory.AddClientAsync(gym));
        }

        var lowered = await admin.PutAsJsonAsync($"/admin/gyms/{gym.Id}/plan", new { plan = "UpTo5Clients" }, Ct);

        Assert.Equal(HttpStatusCode.OK, lowered.StatusCode);
        Assert.Equal(7, (await lowered.Content.ReadFromJsonAsync<AdminGym>(Ct))!.ClientCount);
        foreach (var seeded in clients)
        {
            var client = await factory.CreateClientForAsync(seeded);
            var me = (await client.GetFromJsonAsync<Me>("/me", Ct))!;
            Assert.Equal(seeded.Id, me.UserId);
            Assert.Equal(new MeCoach(gym.Coach.Id, gym.Coach.DisplayName), me.Coach);
        }

        var coach = await factory.CreateClientForAsync(gym.Coach);
        var invited = await coach.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);
        await AssertProblemAsync(invited, HttpStatusCode.BadRequest, LimitOf5);

        var owner = await factory.CreateClientForAsync(gym.Owner);
        var usage = await owner.GetFromJsonAsync<GymUsage>("/gym", Ct);
        Assert.Equal(new GymUsage("UpTo5Clients", 5, 7, 0, 7), usage);
    }

    // --- Accepting ---

    /// <summary>A pending client Invitation is already counted, so accepting it never changes the total.</summary>
    [Fact]
    public async Task Accept_PendingClientInvitation_AfterPlanLoweredBelowCount_Succeeds()
    {
        var gym = await factory.SeedGymAsync();
        await SetPlanAsync(gym.Id, Plan.UpTo30Clients);
        for (var n = 0; n < 5; n++)
        {
            await factory.AddClientAsync(gym);
        }

        var token = (await SeedClientInvitationsAsync(gym, 1))[0];
        await SetPlanAsync(gym.Id, Plan.UpTo5Clients);

        var accepted = await factory.CreateClient().PostAsJsonAsync(
            $"/invitations/{token}/accept", new { name = "Late Client", email = $"late-{Guid.NewGuid():N}@plates.test", password = "Late-password" }, Ct);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    // --- Gym isolation ---

    [Fact]
    public async Task Create_Client_InGymA_WhileGymBIsAtItsLimit_Succeeds()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await SeedFullGymAsync();
        var coachA = await factory.CreateClientForAsync(gymA.Coach);
        var coachB = await factory.CreateClientForAsync(gymB.Coach);

        var inGymB = await coachB.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);
        var inGymA = await coachA.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        await AssertProblemAsync(inGymB, HttpStatusCode.BadRequest, LimitOf5);
        Assert.Equal(HttpStatusCode.Created, inGymA.StatusCode);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(detail, problem!.Detail);
    }

    /// <summary>A seeded Gym on the 5-client Plan at its limit: 3 client users and 2 pending client Invitations.</summary>
    private async Task<SeededGym> SeedFullGymAsync()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddClientAsync(gym);
        await factory.AddClientAsync(gym);
        await SeedClientInvitationsAsync(gym, 2);
        return gym;
    }

    private async Task<List<string>> SeedClientInvitationsAsync(SeededGym gym, int count)
    {
        var tokens = new List<string>();
        for (var n = 0; n < count; n++)
        {
            tokens.Add(await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id));
        }

        return tokens;
    }

    private async Task SetPlanAsync(Guid gymId, Plan plan)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        await db.Gyms.Where(g => g.Id == gymId).ExecuteUpdateAsync(g => g.SetProperty(x => x.Plan, plan), Ct);
    }

    private async Task<(Guid GymId, HttpClient Coach)> SeededCoachAsync()
    {
        var gym = await factory.SeedGymAsync();
        return (gym.Id, await factory.CreateClientForAsync(gym.Coach));
    }

    /// <summary>A Gym created by the administrator with <c>alsoCoach</c>; its owner accepts and logs in.</summary>
    private async Task<(Guid GymId, HttpClient Owner)> OwnerWhoIsAlsoCoachAsync()
    {
        var admin = await factory.CreateClientForAdminAsync();
        var created = await admin.PostAsJsonAsync("/admin/gyms", new { name = $"Coach-owned gym {Guid.NewGuid():N}", alsoCoach = true }, Ct);
        var gym = (await created.Content.ReadFromJsonAsync<CreatedGym>(Ct))!;

        var email = $"owner-coach-{Guid.NewGuid():N}@plates.test";
        var accepted = await factory.CreateClient().PostAsJsonAsync(
            $"/invitations/{TokenOf(gym.OwnerInvitation)}/accept", new { name = "Owner Coach", email, password = "Owner-password" }, Ct);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        return (gym.Gym.Id, await factory.CreateClientForAsync(new SeededUser(Guid.Empty, email, "Owner-password", "Owner Coach", Roles.Owner)));
    }

    private async Task<int> CountInvitationsAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Invitations.IgnoreQueryFilters().CountAsync(i => i.TenantId == gymId, Ct);
    }

    private static string TokenOf(InvitationLink link) => link.Link.Split('/')[^1];

    private sealed record InvitationLink(Guid Id, string[] Roles, DateTimeOffset ExpiresAt, string Link);

    private sealed record CreatedGym(CreatedGymSummary Gym, InvitationLink OwnerInvitation);

    private sealed record CreatedGymSummary(Guid Id, string Name);

    private sealed record Me(Guid UserId, string[] Roles, MeGym Gym, MeCoach? Coach);

    private sealed record MeGym(Guid Id, string Name);

    private sealed record MeCoach(Guid Id, string DisplayName);

    private sealed record ListedInvitation(Guid Id);

    private sealed record AdminGym(int ClientCount);

    private sealed record GymUsage(string Plan, int? ClientLimit, int ClientUsers, int PendingClientInvitations, int ClientCount);
}
