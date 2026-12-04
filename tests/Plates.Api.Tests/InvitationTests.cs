using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

[Collection(ApiCollection.Name)]
public class InvitationTests(PlatesApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- End to end ---

    [Theory]
    [InlineData(false, new[] { "owner" })]
    [InlineData(true, new[] { "coach", "owner" })]
    public async Task AdminCreatesGym_OwnerAcceptsAndLogsIn_AndMeShowsTheRolesAndGym(bool alsoCoach, string[] expectedRoles)
    {
        var admin = await factory.CreateClientForAdminAsync();
        var gymName = $"Accepted gym {Guid.NewGuid():N}";
        var created = await admin.PostAsJsonAsync("/admin/gyms", new { name = gymName, alsoCoach }, Ct);
        var gym = JsonDocument.Parse(await created.Content.ReadAsStringAsync(Ct)).RootElement;
        var gymId = gym.GetProperty("gym").GetProperty("id").GetGuid();
        var token = gym.GetProperty("ownerInvitation").GetProperty("link").GetString()!.Split('/')[^1];
        var email = NewEmail();

        var lookup = await factory.CreateClient().GetFromJsonAsync<InvitationLookup>($"/invitations/{token}", Ct);
        Assert.Equal(gymName, lookup!.GymName);
        Assert.Equal(expectedRoles, lookup.Roles);

        var accepted = await AcceptAsync(token, new { name = "Owner Ona", email, password = "Ona-password" });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var acceptToken = (await accepted.Content.ReadFromJsonAsync<LoginResponse>(Ct))!.Token;

        // The token from accepting and a later login both work.
        var acceptClient = factory.CreateClient();
        acceptClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", acceptToken);
        var owner = await factory.CreateClientForAsync(new SeededUser(Guid.Empty, email, "Ona-password", "Owner Ona", Roles.Owner));
        foreach (var client in new[] { acceptClient, owner })
        {
            var me = JsonDocument.Parse(await client.GetStringAsync("/me", Ct)).RootElement;
            Assert.Equal("Owner Ona", me.GetProperty("displayName").GetString());
            Assert.Equal(expectedRoles, me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
            Assert.Equal(gymId, me.GetProperty("gym").GetProperty("id").GetGuid());
            Assert.Equal(gymName, me.GetProperty("gym").GetProperty("name").GetString());
            Assert.Equal(JsonValueKind.Null, me.GetProperty("coach").ValueKind);
        }
    }

    // --- GET /invitations/{token} ---

    [Fact]
    public async Task Lookup_Anonymous_ReturnsGymNameRolesAndExpiry()
    {
        // Gym filter bypass (lookup): the caller has no Gym, so the Invitation is found past the filter.
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Owner, Roles.Coach], invitedById: null);
        var expiresAt = await GetInvitationAsync(token, i => i.ExpiresAt);

        var response = await factory.CreateClient().GetAsync($"/invitations/{token}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var lookup = await response.Content.ReadFromJsonAsync<InvitationLookup>(Ct);
        Assert.Equal(gym.Name, lookup!.GymName);
        Assert.Equal(["coach", "owner"], lookup.Roles);
        Assert.Equal(expiresAt, lookup.ExpiresAt);
    }

    public static TheoryData<string> UnknownTokens() =>
    [
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", // well-formed, never issued
        "not+base64url!~",
        new string('a', 5000),
    ];

    [Theory]
    [MemberData(nameof(UnknownTokens))]
    public async Task Lookup_UnknownOrMalformedToken_Returns404(string token)
    {
        var response = await factory.CreateClient().GetAsync($"/invitations/{Uri.EscapeDataString(token)}", Ct);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Kvietimas nerastas");
    }

    [Theory]
    [InlineData("expired", HttpStatusCode.Gone, "Kvietimo galiojimas baigėsi")]
    [InlineData("accepted", HttpStatusCode.Conflict, "Kvietimas jau panaudotas")]
    [InlineData("revoked", HttpStatusCode.Gone, "Kvietimas atšauktas")]
    public async Task Lookup_ExpiredAcceptedOrRevoked_ReturnsItsError(string state, HttpStatusCode status, string error)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id, InState(state));

        var response = await factory.CreateClient().GetAsync($"/invitations/{token}", Ct);

        await AssertProblemAsync(response, status, error);
    }

    // --- POST /invitations/{token}/accept ---

    [Fact]
    public async Task Accept_Anonymous_CreatesTheUserInTheInvitationsGymAndMarksItAccepted()
    {
        // Gym filter bypass (accept): the caller has no Gym, so the Invitation is read and updated past the filter.
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var email = NewEmail();

        var response = await AcceptAsync(token, new { name = "  Jonas Jonaitis  ", email = $"  {email}  ", password = "Jonas-password-1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InvitationStatus.Accepted, await GetInvitationAsync(token, i => i.Status));
        await AssertUserIsCoachInGymAsync(email, gym.Id);

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == email, Ct);
        Assert.Equal("Jonas Jonaitis", user.DisplayName);
        Assert.Equal(email, user.UserName);
        Assert.Null(user.CoachId);

        var login = await factory.CreateClient().PostAsJsonAsync("/auth/login", new { email, password = "Jonas-password-1" }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Accept_ClientInvitation_SetsTheCoachToTheInviter_AndMeShowsTheCoach()
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Client], gym.Coach.Id);
        var email = NewEmail();

        var response = await AcceptAsync(token, new { name = "Klientas", email, password = "Klientas-1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var client = await factory.CreateClientForAsync(new SeededUser(Guid.Empty, email, "Klientas-1", "Klientas", Roles.Client));
        var me = JsonDocument.Parse(await client.GetStringAsync("/me", Ct)).RootElement;
        Assert.Equal(["client"], me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(gym.Coach.Id, me.GetProperty("coach").GetProperty("id").GetGuid());
        Assert.Equal(gym.Coach.DisplayName, me.GetProperty("coach").GetProperty("displayName").GetString());
    }

    [Theory]
    [MemberData(nameof(UnknownTokens))]
    public async Task Accept_UnknownOrMalformedToken_Returns404(string token)
    {
        var email = NewEmail();

        var response = await AcceptAsync(token, ValidBody(email));

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Kvietimas nerastas");
        Assert.False(await UserExistsAsync(email));
    }

    [Theory]
    [InlineData("expired", HttpStatusCode.Gone, "Kvietimo galiojimas baigėsi")]
    [InlineData("accepted", HttpStatusCode.Conflict, "Kvietimas jau panaudotas")]
    [InlineData("revoked", HttpStatusCode.Gone, "Kvietimas atšauktas")]
    public async Task Accept_ExpiredAcceptedOrRevoked_IsRefusedWithItsErrorAndCreatesNoUser(string state, HttpStatusCode status, string error)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id, InState(state));
        var email = NewEmail();

        var response = await AcceptAsync(token, ValidBody(email));

        await AssertProblemAsync(response, status, error);
        Assert.False(await UserExistsAsync(email));
    }

    [Theory]
    [InlineData(0, HttpStatusCode.Gone)]
    [InlineData(1, HttpStatusCode.OK)]
    public async Task Accept_AtTheExactExpiry_IsExpired_OneSecondBefore_IsAccepted(int secondsLeft, HttpStatusCode expected)
    {
        var gym = await factory.SeedGymAsync();
        using var frozen = factory.Clock.Freeze(out var now);
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id, i => i.ExpiresAt = now.AddSeconds(secondsLeft));

        var response = await AcceptAsync(token, ValidBody(NewEmail()));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Accept_WithShortPasswordEmptyNameAndInvalidEmail_ReturnsAllErrorsTogether()
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var usersBefore = await CountUsersAsync(gym.Id);

        var response = await AcceptAsync(token, new { name = "", email = "not-an-email", password = "1234567" });

        var errors = await AssertValidationProblemAsync(response);
        Assert.Equal(["Įveskite vardą"], errors["name"]);
        Assert.Equal(["Neteisingas el. pašto adresas"], errors["email"]);
        Assert.Equal(["Slaptažodis turi būti bent 8 simbolių"], errors["password"]);
        Assert.Equal(3, errors.Count);
        Assert.Equal(usersBefore, await CountUsersAsync(gym.Id));
        Assert.Equal(InvitationStatus.Pending, await GetInvitationAsync(token, i => i.Status));
    }

    [Theory]
    [InlineData("other-gym")]
    [InlineData("other-gym-upper-case")]
    [InlineData("same-gym")]
    [InlineData("admin")]
    public async Task Accept_EmailAlreadyUsed_Returns400AndCreatesNoUser(string owner)
    {
        // Gym filter bypass (accept, email check): emails are unique across all Gyms, so users of every Gym
        // and the administrator (no Gym) are checked past the filter.
        var gym = await factory.SeedGymAsync();
        var otherGym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var email = owner switch
        {
            "other-gym" => otherGym.Coach.Email,
            "other-gym-upper-case" => otherGym.Coach.Email.ToUpperInvariant(),
            "same-gym" => gym.Client.Email,
            "admin" => PlatesApiFactory.AdminEmail,
            _ => throw new ArgumentOutOfRangeException(nameof(owner), owner, null),
        };
        var usersBefore = await CountUsersAsync(gym.Id);

        var response = await AcceptAsync(token, ValidBody(email));

        var errors = await AssertValidationProblemAsync(response);
        Assert.Equal(["Šis el. paštas jau naudojamas"], Assert.Single(errors).Value);
        Assert.Equal(usersBefore, await CountUsersAsync(gym.Id));
        Assert.Equal(InvitationStatus.Pending, await GetInvitationAsync(token, i => i.Status));
    }

    [Fact]
    public async Task Accept_EmailAlreadyUsed_IsReportedTogetherWithTheOtherErrors()
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);

        var response = await AcceptAsync(token, new { name = "", email = gym.Coach.Email, password = "short" });

        var errors = await AssertValidationProblemAsync(response);
        Assert.Equal(["Šis el. paštas jau naudojamas"], errors["email"]);
        Assert.Equal(3, errors.Count);
    }

    public static TheoryData<string?> InvalidEmails() =>
    [
        "",
        "   ",
        (string?)null,
        "no-at",
        "a@",
        "@plates.test",
        "Jonas <jonas@plates.test>",
        new string('a', 257 - "@plates.test".Length) + "@plates.test", // 257 characters
    ];

    [Theory]
    [MemberData(nameof(InvalidEmails))]
    public async Task Accept_WithInvalidEmail_Returns400(string? email)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);

        var response = await AcceptAsync(token, new { name = "Jonas", email, password = "Jonas-password" });

        var errors = await AssertValidationProblemAsync(response);
        Assert.Equal(["Neteisingas el. pašto adresas"], Assert.Single(errors).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Accept_WithEmptyOrWhitespaceName_Returns400(string? name)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);

        var response = await AcceptAsync(token, new { name, email = NewEmail(), password = "Jonas-password" });

        var errors = await AssertValidationProblemAsync(response);
        Assert.Equal(["Įveskite vardą"], errors["name"]);
    }

    [Theory]
    [InlineData(201, HttpStatusCode.BadRequest)]
    [InlineData(200, HttpStatusCode.OK)]
    public async Task Accept_WithNameLongerThan200Characters_Returns400(int length, HttpStatusCode expected)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);

        var response = await AcceptAsync(token, new { name = new string('a', length), email = NewEmail(), password = "Jonas-password" });

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.BadRequest)
        {
            var errors = await AssertValidationProblemAsync(response);
            Assert.Equal(["Vardas negali būti ilgesnis nei 200 simbolių"], errors["name"]);
        }
    }

    [Theory]
    [InlineData("abcdefg", HttpStatusCode.BadRequest)] // 7 characters
    [InlineData("abcdefgh", HttpStatusCode.OK)] // 8 lower-case letters: Identity's default rules are off
    public async Task Accept_PasswordOf7CharactersIsRefused_8LowerCaseLettersAreAccepted(string password, HttpStatusCode expected)
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);

        var response = await AcceptAsync(token, new { name = "Jonas", email = NewEmail(), password });

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.BadRequest)
        {
            var errors = await AssertValidationProblemAsync(response);
            Assert.Equal(["Slaptažodis turi būti bent 8 simbolių"], Assert.Single(errors).Value);
        }
    }

    [Fact]
    public async Task Accept_WithEmailContainingCharactersOutsideIdentitysDefaultSet_IsAccepted()
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var email = $"žygimantas.o'brien!{Guid.NewGuid():N}@plates.test";

        var response = await AcceptAsync(token, ValidBody(email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await UserExistsAsync(email));
    }

    // --- Single use ---

    [Fact]
    public async Task Accept_SameTokenTwice_SecondReturns409_AndOnlyOneUserExists()
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var usersBefore = await CountUsersAsync(gym.Id);
        var secondEmail = NewEmail();

        var first = await AcceptAsync(token, ValidBody(NewEmail()));
        var second = await AcceptAsync(token, ValidBody(secondEmail));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await AssertProblemAsync(second, HttpStatusCode.Conflict, "Kvietimas jau panaudotas");
        Assert.Equal(usersBefore + 1, await CountUsersAsync(gym.Id));
        Assert.False(await UserExistsAsync(secondEmail));
    }

    [Fact]
    public async Task Accept_SameTokenFiveTimesInParallel_ExactlyOneCreatesAUser()
    {
        var gym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var usersBefore = await CountUsersAsync(gym.Id);

        // All five are started before any is awaited.
        var requests = Enumerable.Range(0, 5).Select(_ => AcceptAsync(token, ValidBody(NewEmail()))).ToList();
        var responses = await Task.WhenAll(requests);

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var conflict in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await AssertProblemAsync(conflict, HttpStatusCode.Conflict, "Kvietimas jau panaudotas");
        }

        Assert.Equal(usersBefore + 1, await CountUsersAsync(gym.Id));
        Assert.Equal(InvitationStatus.Accepted, await GetInvitationAsync(token, i => i.Status));
    }

    [Fact]
    public async Task Accept_FiveInvitationsWithTheSameEmailInParallel_OneSucceeds_TheOthersGetEmailInUseAndStayPending()
    {
        // Past the email check, the unique user name index decides; its violation becomes the Lithuanian error.
        var gym = await factory.SeedGymAsync();
        var tokens = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            tokens.Add(await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id));
        }

        var email = NewEmail();

        var requests = tokens.Select(token => AcceptAsync(token, ValidBody(email))).ToList();
        var responses = await Task.WhenAll(requests);

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            var errors = await AssertValidationProblemAsync(refused);
            Assert.Equal(["Šis el. paštas jau naudojamas"], Assert.Single(errors).Value);
        }

        var statuses = new List<InvitationStatus>();
        foreach (var token in tokens)
        {
            statuses.Add(await GetInvitationAsync(token, i => i.Status));
        }

        Assert.Equal(1, statuses.Count(s => s == InvitationStatus.Accepted));
        Assert.Equal(4, statuses.Count(s => s == InvitationStatus.Pending));
    }

    // --- Gym isolation ---

    [Fact]
    public async Task Accept_WithTenantIdInTheBody_IgnoresIt_AndTheUserLandsInTheInvitationsGym()
    {
        var gym = await factory.SeedGymAsync();
        var otherGym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var email = NewEmail();

        var response = await AcceptAsync(token, new
        {
            name = "Jonas", email, password = "Jonas-password",
            tenantId = otherGym.Id, gymId = otherGym.Id, roles = new[] { "owner" },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertUserIsCoachInGymAsync(email, gym.Id);
    }

    [Fact]
    public async Task Accept_WithAnotherGymsJwt_StillLandsInTheInvitationsGym()
    {
        var gym = await factory.SeedGymAsync();
        var otherGym = await factory.SeedGymAsync();
        var token = await factory.SeedInvitationAsync(gym.Id, [Roles.Coach], gym.Owner.Id);
        var otherGymOwner = await factory.CreateClientForAsync(otherGym.Owner);
        var email = NewEmail();

        var lookup = await otherGymOwner.GetAsync($"/invitations/{token}", Ct);
        var response = await AcceptAsync(token, ValidBody(email), otherGymOwner);

        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertUserIsCoachInGymAsync(email, gym.Id);
    }

    private async Task AssertUserIsCoachInGymAsync(string email, Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == email, Ct);
        Assert.Equal(gymId, user.TenantId);
        var roles = await db.UserRoles.Where(ur => ur.UserId == user.Id)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name).ToListAsync(Ct);
        Assert.Equal(["coach"], roles);
    }

    private static async Task<IDictionary<string, string[]>> AssertValidationProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
        return problem!.Errors;
    }

    private static object ValidBody(string email) => new { name = "Jonas", email, password = "Jonas-password" };

    private async Task<bool> UserExistsAsync(string email)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var normalized = email.ToUpperInvariant();
        return await db.Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedUserName == normalized, Ct);
    }

    private async Task<int> CountUsersAsync(Guid gymId)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        return await db.Users.IgnoreQueryFilters().CountAsync(u => u.TenantId == gymId, Ct);
    }

    private Task<HttpResponseMessage> AcceptAsync(string token, object body, HttpClient? client = null) =>
        (client ?? factory.CreateClient()).PostAsJsonAsync($"/invitations/{Uri.EscapeDataString(token)}/accept", body, Ct);

    private static string NewEmail() => $"invitee-{Guid.NewGuid():N}@plates.test";

    /// <summary>Puts a seeded Invitation into a state that cannot be accepted.</summary>
    private static Action<Invitation> InState(string state) => state switch
    {
        "expired" => i => i.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1),
        "accepted" => i => i.Status = InvitationStatus.Accepted,
        "revoked" => i => i.Status = InvitationStatus.Revoked,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(detail, problem!.Detail);
    }

    private async Task<T> GetInvitationAsync<T>(string token, System.Linq.Expressions.Expression<Func<Invitation, T>> select)
    {
        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var hash = Invitations.InvitationIssuer.Hash(token);
        return await db.Invitations.IgnoreQueryFilters().Where(i => i.TokenHash == hash).Select(select).SingleAsync(Ct);
    }

    private sealed record InvitationLookup(string GymName, string[] Roles, DateTimeOffset ExpiresAt);
}
