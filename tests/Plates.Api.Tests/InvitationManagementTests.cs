using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

/// <summary>The inviter's endpoints: <c>POST</c>, <c>GET</c> and <c>DELETE /invitations</c>.</summary>
[Collection(ApiCollection.Name)]
public class InvitationManagementTests(PlatesApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- End to end ---

    [Fact]
    public async Task AdminCreatesGym_OwnerInvitesCoach_CoachAcceptsAndLogsIn_AndMeShowsCoachInSameGym()
    {
        var admin = await factory.CreateClientForAdminAsync();
        var gymName = $"Coached gym {Guid.NewGuid():N}";
        var created = await admin.PostAsJsonAsync("/admin/gyms", new { name = gymName, alsoCoach = false }, Ct);
        var gym = (await created.Content.ReadFromJsonAsync<CreatedGym>(Ct))!;

        var ownerEmail = $"owner-{Guid.NewGuid():N}@plates.test";
        var ownerAccepted = await factory.CreateClient().PostAsJsonAsync(
            $"/invitations/{TokenOf(gym.OwnerInvitation)}/accept", new { name = "Owner Ona", email = ownerEmail, password = "Ona-password" }, Ct);
        Assert.Equal(HttpStatusCode.OK, ownerAccepted.StatusCode);
        var owner = await factory.CreateClientForAsync(new SeededUser(Guid.Empty, ownerEmail, "Ona-password", "Owner Ona", Roles.Owner));

        var invited = await owner.PostAsJsonAsync("/invitations", new { role = "coach" }, Ct);
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        var coachInvitation = (await invited.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;

        var coachEmail = $"coach-{Guid.NewGuid():N}@plates.test";
        var coachAccepted = await factory.CreateClient().PostAsJsonAsync(
            $"/invitations/{TokenOf(coachInvitation)}/accept", new { name = "Coach Kęstas", email = coachEmail, password = "Kestas-password" }, Ct);
        Assert.Equal(HttpStatusCode.OK, coachAccepted.StatusCode);
        var coach = await factory.CreateClientForAsync(new SeededUser(Guid.Empty, coachEmail, "Kestas-password", "Coach Kęstas", Roles.Coach));

        var me = (await coach.GetFromJsonAsync<Me>("/me", Ct))!;
        Assert.Equal("Coach Kęstas", me.DisplayName);
        Assert.Equal(["coach"], me.Roles);
        Assert.Equal(new MeGym(gym.Gym.Id, gymName), me.Gym);
    }

    // --- POST /invitations ---

    [Fact]
    public async Task Create_ByOwnerWithCoachRole_Returns201WithLink_AndStoresPendingInvitationExpiringIn7DaysWithOwnerAsInviter()
    {
        var gym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);
        using var _ = factory.Clock.Freeze(out var now);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "coach" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        Assert.Equal(["coach"], link.Roles);
        Assert.Equal(now.AddDays(7), link.ExpiresAt);

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var stored = await db.Invitations.IgnoreQueryFilters().SingleAsync(i => i.Id == link.Id, Ct);
        Assert.Equal(gym.Id, stored.TenantId);
        Assert.Equal(["coach"], stored.Roles);
        Assert.Equal(gym.Owner.Id, stored.InvitedById);
        Assert.Equal(InvitationStatus.Pending, stored.Status);
        Assert.Equal(now, stored.CreatedAt);
        Assert.Equal(now.AddDays(7), stored.ExpiresAt);

        var lookup = await factory.CreateClient().GetAsync($"/invitations/{TokenOf(link)}", Ct);
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
    }

    [Theory]
    [InlineData("coach")]
    [InlineData("client")]
    [InlineData("platform-admin")]
    public async Task Create_CoachRole_ByCoachClientOrAdmin_Returns403(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var caller = callerRole == Roles.PlatformAdmin
            ? await factory.CreateClientForAdminAsync()
            : await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await caller.PostAsJsonAsync("/invitations", new { role = "coach" }, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, await CountInvitationsAsync(gym.Id));
    }

    [Fact]
    public async Task Create_IgnoresTenantIdInBody_InvitationLandsInCallersGym()
    {
        var gym = await factory.SeedGymAsync();
        var otherGym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsJsonAsync("/invitations", new { role = "coach", tenantId = otherGym.Id }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<InvitationLink>(Ct))!;
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        Assert.Equal(gym.Id, await db.Invitations.IgnoreQueryFilters().Where(i => i.Id == link.Id).Select(i => i.TenantId).SingleAsync(Ct));
        Assert.Equal(0, await CountInvitationsAsync(otherGym.Id));
    }

    public static TheoryData<string> RolesThatCannotBeInvited() =>
    [
        """{}""",
        """{ "role": null }""",
        """{ "role": "" }""",
        """{ "role": "owner" }""",
        """{ "role": "platform-admin" }""",
        """{ "role": "Coach" }""",
        """{ "role": "nonsense" }""",
    ];

    [Theory]
    [MemberData(nameof(RolesThatCannotBeInvited))]
    public async Task Create_ByOwner_WithRoleThatCannotBeInvited_Returns400(string body)
    {
        var gym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.PostAsync("/invitations", JsonBody(body), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
        Assert.Equal(["Šios rolės kviesti negalima"], problem!.Errors["role"]);
        Assert.Equal(0, await CountInvitationsAsync(gym.Id));
    }

    // --- GET /invitations ---

    [Fact]
    public async Task List_ReturnsOnlyPendingUnexpiredInvitationsOfCallersGym()
    {
        var gym = await factory.SeedGymAsync();
        await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id, i => i.Status = InvitationStatus.Accepted);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id, i => i.Status = InvitationStatus.Revoked);
        await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id, i => i.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1));
        var byAdmin = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach, Roles.Owner], invitedById: null,
            i => i.CreatedAt = i.CreatedAt.AddMinutes(-1));
        var byOwner = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var list = (await owner.GetFromJsonAsync<ListedInvitation[]>("/invitations", Ct))!;

        // Newest first.
        Assert.Equal([await GetInvitationAsync(byOwner), await GetInvitationAsync(byAdmin)], list.Select(i => i.Id));
        var fromOwner = await GetInvitationAsync(byOwner, i => new { i.CreatedAt, i.ExpiresAt });
        Assert.Equal(["coach"], list[0].Roles);
        Assert.Equal(new InvitedBy(gym.Owner.Id, gym.Owner.DisplayName), list[0].InvitedBy);
        Assert.Equal(fromOwner.CreatedAt, list[0].CreatedAt);
        Assert.Equal(fromOwner.ExpiresAt, list[0].ExpiresAt);
        // The administrator has no Gym, so the gym filter never finds them as an inviter.
        Assert.Equal(["coach", "owner"], list[1].Roles);
        Assert.Null(list[1].InvitedBy);
    }

    [Fact]
    public async Task List_ByOwnerOfGymB_IsEmpty_WhileGymAHasPendingInvitations()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        await factory.SeedInvitationAsync(gymA.Id, [Roles.Coach], gymA.Owner.Id);
        var ownerB = await factory.CreateClientForAsync(gymB.Owner);

        var list = await ownerB.GetFromJsonAsync<ListedInvitation[]>("/invitations", Ct);

        Assert.Empty(list!);
    }

    [Theory]
    [InlineData("coach")]
    [InlineData("client")]
    public async Task List_ByCoachOrClient_Returns403(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var caller = await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await caller.GetAsync("/invitations", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    // --- DELETE /invitations/{id} ---

    [Fact]
    public async Task Revoke_Pending_Returns204_ThenAcceptingGivesRevoked_AndItLeavesTheList()
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var id = await GetInvitationAsync(token);
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.DeleteAsync($"/invitations/{id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(InvitationStatus.Revoked, await GetInvitationAsync(token, i => i.Status));
        var accept = await factory.CreateClient().PostAsJsonAsync(
            $"/invitations/{token}/accept", new { name = "Jonas", email = $"revoked-{Guid.NewGuid():N}@plates.test", password = "Jonas-password" }, Ct);
        await AssertProblemAsync(accept, HttpStatusCode.Gone, "Kvietimas atšauktas");
        Assert.Empty((await owner.GetFromJsonAsync<ListedInvitation[]>("/invitations", Ct))!);
    }

    [Theory]
    [InlineData("accepted", InvitationStatus.Accepted)]
    [InlineData("revoked", InvitationStatus.Revoked)]
    [InlineData("expired", InvitationStatus.Pending)]
    public async Task Revoke_AcceptedRevokedOrExpired_Returns400_AndLeavesItUnchanged(string state, InvitationStatus status)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id, state switch
        {
            "accepted" => i => i.Status = InvitationStatus.Accepted,
            "revoked" => i => i.Status = InvitationStatus.Revoked,
            _ => i => i.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1),
        });
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.DeleteAsync($"/invitations/{await GetInvitationAsync(token)}", Ct);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Atšaukti galima tik laukiantį kvietimą");
        Assert.Equal(status, await GetInvitationAsync(token, i => i.Status));
    }

    [Fact]
    public async Task Revoke_UnknownId_Returns404()
    {
        var gym = await factory.SeedGymAsync();
        var owner = await factory.CreateClientForAsync(gym.Owner);

        var response = await owner.DeleteAsync($"/invitations/{Guid.NewGuid()}", Ct);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Kvietimas nerastas");
    }

    [Fact]
    public async Task Revoke_GymAsInvitation_ByOwnerOfGymB_Returns404_AndLeavesItPending()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gymA.Id, [Roles.Coach], gymA.Owner.Id);
        var ownerB = await factory.CreateClientForAsync(gymB.Owner);

        var response = await ownerB.DeleteAsync($"/invitations/{await GetInvitationAsync(token)}", Ct);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Kvietimas nerastas");
        Assert.Equal(InvitationStatus.Pending, await GetInvitationAsync(token, i => i.Status));
    }

    [Theory]
    [InlineData("coach")]
    [InlineData("client")]
    public async Task Revoke_ByCoachOrClient_Returns403_AndLeavesItPending(string callerRole)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var caller = await factory.CreateClientForAsync(gym.UserInRole(callerRole));

        var response = await caller.DeleteAsync($"/invitations/{await GetInvitationAsync(token)}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(InvitationStatus.Pending, await GetInvitationAsync(token, i => i.Status));
    }

    // --- All three ---

    /// <summary>The token endpoints share the <c>/invitations</c> group and are anonymous; these must not be.</summary>
    [Theory]
    [InlineData("create")]
    [InlineData("list")]
    [InlineData("revoke")]
    public async Task NewEndpoints_WithoutToken_Return401(string endpoint)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var anonymous = factory.CreateClient();

        var response = endpoint switch
        {
            "create" => await anonymous.PostAsJsonAsync("/invitations", new { role = "coach" }, Ct),
            "list" => await anonymous.GetAsync("/invitations", Ct),
            "revoke" => await anonymous.DeleteAsync($"/invitations/{await GetInvitationAsync(token)}", Ct),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
        };

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, await CountInvitationsAsync(gym.Id));
        Assert.Equal(InvitationStatus.Pending, await GetInvitationAsync(token, i => i.Status));
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(detail, problem!.Detail);
    }

    private async Task<Guid> GetInvitationAsync(string token) => await GetInvitationAsync(token, i => i.Id);

    private async Task<T> GetInvitationAsync<T>(string token, System.Linq.Expressions.Expression<Func<Invitation, T>> select)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var hash = Invitations.InvitationIssuer.Hash(token);
        return await db.Invitations.IgnoreQueryFilters().Where(i => i.TokenHash == hash).Select(select).SingleAsync(Ct);
    }

    private static StringContent JsonBody(string json) => new(json, System.Text.Encoding.UTF8, "application/json");

    /// <summary>The Gym's Invitations, apart from any the test seeded itself.</summary>
    private async Task<int> CountInvitationsAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Invitations.IgnoreQueryFilters().CountAsync(i => i.TenantId == gymId, Ct);
    }

    private static string TokenOf(InvitationLink link) => link.Link.Split('/')[^1];

    private sealed record InvitationLink(Guid Id, string[] Roles, DateTimeOffset ExpiresAt, string Link);

    private sealed record CreatedGym(CreatedGymSummary Gym, InvitationLink OwnerInvitation);

    private sealed record CreatedGymSummary(Guid Id, string Name);

    private sealed record Me(string DisplayName, string[] Roles, MeGym Gym);

    private sealed record MeGym(Guid Id, string Name);

    private sealed record InvitedBy(Guid Id, string DisplayName);

    private sealed record ListedInvitation(Guid Id, string[] Roles, InvitedBy? InvitedBy, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);
}
