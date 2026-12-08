using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>
/// A client Invitation for a chosen coach (<c>coachId</c> on <c>POST /invitations</c>), the coach shown in
/// <c>GET /invitations</c>, and <c>GET /coaches</c> for the owner's form (step 7 slice 02).
/// </summary>
[Collection(ApiCollection.Name)]
public class OwnerClientInvitationTests(PlatesApiFactory factory)
{
    private const string ChooseCoach = "Pasirinkite trenerį";
    private const string CoachOnlyForClient = "Trenerį galima nurodyti tik kviečiant klientą";
    private const string CoachNotFound = "Treneris nerastas";
    private const string LimitOf5 = "Pasiekta plano klientų riba (5). Norėdami pakviesti daugiau klientų, pakeiskite planą.";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- Owner without the coach role ---

    [Fact]
    public async Task OwnerWithoutCoachRole_WithGymCoach_Returns201_StoresThatCoach_AndAcceptingGivesTheClientThatCoach()
    {
        var gym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "client", coachId = gym.Coach.Id }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        var stored = await GetInvitationAsync(link.Id);
        Assert.Equal(gym.Coach.Id, stored.CoachId);
        Assert.Equal(gym.Owner.Id, stored.InvitedById);

        var client = await AcceptAsync(link);
        var me = (await client.GetFromJsonAsync<Me>("/me", Ct))!;
        Assert.Equal(new Person(gym.Coach.Id, gym.Coach.DisplayName), me.Coach);
    }

    // Owner without the coach role and no coachId: ClientInvitationTests.Create_ClientRole_ByOwnerWithoutCoachRole_WithoutCoachId_Returns400.

    // --- Owner who is also a coach ---

    [Fact]
    public async Task OwnerWhoIsAlsoCoach_WithoutCoachId_StoresTheOwnerAsCoach()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddRoleAsync(gym.Owner, Roles.Coach);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "client" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        Assert.Equal(gym.Owner.Id, (await GetInvitationAsync(link.Id)).CoachId);
    }

    [Fact]
    public async Task OwnerWhoIsAlsoCoach_WithAnotherGymCoach_StoresThatCoach()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddRoleAsync(gym.Owner, Roles.Coach);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "client", coachId = gym.Coach.Id }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        Assert.Equal(gym.Coach.Id, (await GetInvitationAsync(link.Id)).CoachId);
    }

    // --- Coach (not owner) ---

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Coach_WithoutCoachIdOrWithOwnId_Returns201_WithCallerAsCoach(bool sendOwnId)
    {
        var gym = await factory.SeedGymAsync();
        var coach = await factory.CreateClientForAsync(gym.Coach);
        object body = sendOwnId ? new { role = "client", coachId = gym.Coach.Id } : new { role = "client" };

        var response = await coach.PostAsJsonAsync("/invitations", body, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        Assert.Equal(gym.Coach.Id, (await GetInvitationAsync(link.Id)).CoachId);
    }

    [Fact]
    public async Task Coach_WithAnotherCoachsId_Returns403_AndStoresNothing()
    {
        var gym = await factory.SeedGymAsync();
        var otherCoach = await factory.AddCoachAsync(gym);
        var coach = await factory.CreateClientForAsync(gym.Coach);

        var response = await coach.PostAsJsonAsync("/invitations", new { role = "client", coachId = otherCoach.Id }, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, await CountInvitationsAsync(gym.Id));
    }

    // --- Invalid coachId ---

    [Fact]
    public async Task CoachId_WithCoachRole_Returns400_AndStoresNothing()
    {
        var gym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "coach", coachId = gym.Coach.Id }, Ct);

        await AssertFieldErrorAsync(response, "coachId", CoachOnlyForClient);
        Assert.Equal(0, await CountInvitationsAsync(gym.Id));
    }

    [Theory]
    [InlineData("missing user")]
    [InlineData("client")]
    [InlineData("owner without coach role")]
    public async Task CoachId_NotACoachOfTheGym_Returns400_AndStoresNothing(string who)
    {
        var gym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);
        var coachId = who switch
        {
            "missing user" => Guid.NewGuid(),
            "client" => gym.Client.Id,
            _ => gym.Owner.Id,
        };

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "client", coachId }, Ct);

        await AssertFieldErrorAsync(response, "coachId", CoachNotFound);
        Assert.Equal(0, await CountInvitationsAsync(gym.Id));
    }

    // --- Accepting ---

    [Fact]
    public async Task Accept_ClientInvitationWithoutCoachId_GivesTheInviterAsCoach()
    {
        var gym = await factory.SeedGymAsync();
        // Inserted directly, without CoachId, as a pending Invitation created before the migration.
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        Assert.Null((await GetInvitationByTokenAsync(token)).CoachId);

        var client = await AcceptAsync(token);

        var me = (await client.GetFromJsonAsync<Me>("/me", Ct))!;
        Assert.Equal(new Person(gym.Coach.Id, gym.Coach.DisplayName), me.Coach);
    }

    // --- The client limit ---

    [Fact]
    public async Task OwnerClientInvitation_AtTheLimit_Returns400WithLimitError_AndStoresNothing()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddClientAsync(gym);
        await factory.AddClientAsync(gym);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "client", coachId = gym.Coach.Id }, Ct);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, LimitOf5);
        Assert.Equal(2, await CountInvitationsAsync(gym.Id));
    }

    // --- GET /invitations ---

    [Fact]
    public async Task List_ShowsTheCoachOfClientInvitations_FallingBackToTheInviter_AndNullForCoachInvitations()
    {
        var gym = await factory.SeedGymAsync();
        var otherCoach = await factory.AddCoachAsync(gym);
        var owner = await factory.CreateClientForAsync(gym.Owner);
        var forOtherCoach = await owner.PostAsJsonAsync("/invitations", new { role = "client", coachId = otherCoach.Id }, Ct);
        var chosen = (await forOtherCoach.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        var legacy = await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        var coachInvitation = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);

        var legacyId = (await GetInvitationByTokenAsync(legacy)).Id;
        var coachInvitationId = (await GetInvitationByTokenAsync(coachInvitation)).Id;

        var list = (await owner.GetFromJsonAsync<ListedInvitation[]>("/invitations", Ct))!;

        Assert.Equal(3, list.Length);
        Assert.Equal(new Person(otherCoach.Id, otherCoach.DisplayName), list.Single(i => i.Id == chosen.Id).Coach);
        Assert.Equal(new Person(gym.Coach.Id, gym.Coach.DisplayName), list.Single(i => i.Id == legacyId).Coach);
        Assert.Null(list.Single(i => i.Id == coachInvitationId).Coach);
    }

    // --- GET /coaches ---

    [Fact]
    public async Task Coaches_ByOwner_ListsTheGymsCoaches_OwnerCoachIncluded_InLithuanianNameOrder()
    {
        var gym = await factory.SeedGymAsync();
        await factory.AddRoleAsync(gym.Owner, Roles.Coach);
        var second = await factory.AddCoachAsync(gym);
        var third = await factory.AddCoachAsync(gym);
        // Lithuanian order puts S before Š and Z before Ž; an accent-insensitive order would not.
        await RenameAsync(gym.Owner.Id, "Žilvinas");
        await RenameAsync(gym.Coach.Id, "Šarūnas");
        await RenameAsync(second.Id, "Zenonas");
        await RenameAsync(third.Id, "Simas");
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var coaches = (await owner.GetFromJsonAsync<Person[]>("/coaches", Ct))!;

        Assert.Equal(
            [
                new Person(third.Id, "Simas"),
                new Person(gym.Coach.Id, "Šarūnas"),
                new Person(second.Id, "Zenonas"),
                new Person(gym.Owner.Id, "Žilvinas"),
            ],
            coaches);
    }

    [Theory]
    [InlineData("coach")]
    [InlineData("client")]
    [InlineData("platform-admin")]
    public async Task Coaches_ByCoachClientOrAdmin_Returns403(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var caller = callerRole == Roles.PlatformAdmin
            ? await factory.CreateClientForAdminAsync()
            : await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await caller.GetAsync("/coaches", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Coaches_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/coaches", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- Gym isolation ---

    [Fact]
    public async Task GymIsolation_CoachIdOfAnotherGymsCoach_Returns400CoachNotFound_AndStoresNothingInEitherGym()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var ownerA = await factory.CreateClientForAsync(gymA.Owner);

        var response = await ownerA.PostAsJsonAsync("/invitations", new { role = "client", coachId = gymB.Coach.Id }, Ct);

        await AssertFieldErrorAsync(response, "coachId", CoachNotFound);
        Assert.Equal(0, await CountInvitationsAsync(gymA.Id));
        Assert.Equal(0, await CountInvitationsAsync(gymB.Id));
    }

    [Fact]
    public async Task GymIsolation_Coaches_NeverListsAnotherGymsCoaches()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        await factory.AddCoachAsync(gymB);
        var ownerA = await factory.CreateClientForAsync(gymA.Owner);

        var coaches = (await ownerA.GetFromJsonAsync<Person[]>("/coaches", Ct))!;

        Assert.Equal([new Person(gymA.Coach.Id, gymA.Coach.DisplayName)], coaches);
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
        Assert.Equal([message], problem!.Errors[field]);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(detail, problem!.Detail);
    }

    private Task<HttpClient> AcceptAsync(InvitationLink link) => AcceptAsync(link.Link.Split('/')[^1]);

    /// <summary>Accepts the Invitation as a new person and returns an HttpClient signed in as them.</summary>
    private async Task<HttpClient> AcceptAsync(string token)
    {
        var email = $"client-{Guid.NewGuid():N}@plates.test";
        var accepted = await factory.CreateClient().PostAsJsonAsync(
            $"/invitations/{token}/accept", new { name = "Client Rūta", email, password = "Ruta-password" }, Ct);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        return await factory.CreateClientForAsync(new SeededUser(Guid.Empty, email, "Ruta-password", "Client Rūta", Roles.Client));
    }

    private async Task<Invitation> GetInvitationAsync(Guid id)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Invitations.IgnoreQueryFilters().AsNoTracking().SingleAsync(i => i.Id == id, Ct);
    }

    private async Task<Invitation> GetInvitationByTokenAsync(string token)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var hash = Invitations.InvitationIssuer.Hash(token);
        return await db.Invitations.IgnoreQueryFilters().AsNoTracking().SingleAsync(i => i.TokenHash == hash, Ct);
    }

    private async Task<int> CountInvitationsAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Invitations.IgnoreQueryFilters().CountAsync(i => i.TenantId == gymId, Ct);
    }

    private async Task RenameAsync(Guid userId, string displayName)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.DisplayName, displayName), Ct);
    }

    private sealed record InvitationLink(Guid Id, string[] Roles, DateTimeOffset ExpiresAt, string Link);

    private sealed record Me(Guid UserId, Person? Coach);

    private sealed record Person(Guid Id, string DisplayName);

    private sealed record ListedInvitation(Guid Id, string[] Roles, Person? InvitedBy, Person? Coach);
}
