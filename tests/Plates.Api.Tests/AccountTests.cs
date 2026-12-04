using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

[Collection(ApiCollection.Name)]
public class AccountTests(PlatesApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // --- POST /auth/login ---

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsJwt()
    {
        var gym = await factory.SeedGymAsync();
        var client = factory.CreateClient();
        var before = DateTimeOffset.UtcNow;

        var response = await client.PostAsJsonAsync("/auth/login", new { email = gym.Coach.Email, password = gym.Coach.Password }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(Ct);
        Assert.Equal(3, login!.Token.Split('.').Length);
        // Lifetime 8 hours, in the response and in the token itself.
        Assert.InRange(login.ExpiresAt, before.AddHours(8).AddSeconds(-1), DateTimeOffset.UtcNow.AddHours(8).AddSeconds(1));
        Assert.Equal(login.ExpiresAt.UtcDateTime, new JsonWebToken(login.Token).ValidTo, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Login_WithEmailPaddedWithSpaces_ReturnsJwt()
    {
        var gym = await factory.SeedGymAsync();

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/auth/login", new { email = $"  {gym.Coach.Email}  ", password = gym.Coach.Password }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("", "Some-password-1")]
    [InlineData("coach", "")]
    [InlineData("coach", null)]
    [InlineData(null, "Some-password-1")]
    public async Task Login_WithEmptyEmailOrPassword_Returns401(string? email, string? password)
    {
        var gym = await factory.SeedGymAsync();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login", new { email = email == "coach" ? gym.Coach.Email : email, password }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal("Neteisingas el. paštas arba slaptažodis", problem!.Detail);
    }

    [Fact]
    public async Task Login_WithWrongPasswordOrUnknownEmail_Returns401WithTheSameBody()
    {
        var gym = await factory.SeedGymAsync();
        var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync("/auth/login", new { email = gym.Coach.Email, password = "Wrong-password-1" }, Ct);
        var unknownEmail = await client.PostAsJsonAsync("/auth/login", new { email = "nobody@plates.test", password = "Wrong-password-1" }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        var wrongPasswordProblem = await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        var unknownEmailProblem = await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal(401, wrongPasswordProblem!.Status);
        Assert.Equal("Neteisingas el. paštas arba slaptažodis", wrongPasswordProblem.Detail);
        // traceId differs per request and is ignored.
        Assert.Equal(
            (wrongPasswordProblem.Status, wrongPasswordProblem.Title, wrongPasswordProblem.Detail),
            (unknownEmailProblem!.Status, unknownEmailProblem.Title, unknownEmailProblem.Detail));
    }

    // --- GET /me ---

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/me", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithTokenSignedByAWrongKey_Returns401()
    {
        var gym = await factory.SeedGymAsync();
        var token = CreateToken(gym.Owner, gym.Id, "a-wrong-signing-key-that-is-at-least-32-bytes", expires: DateTime.UtcNow.AddHours(1));

        var response = await GetMeWithTokenAsync(token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithExpiredToken_Returns401()
    {
        var gym = await factory.SeedGymAsync();
        var signingKey = factory.Services.GetRequiredService<IConfiguration>()["Jwt:SigningKey"]!;
        var token = CreateToken(gym.Owner, gym.Id, signingKey, expires: DateTime.UtcNow.AddHours(-1));

        var response = await GetMeWithTokenAsync(token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("coach")]
    [InlineData("client")]
    public async Task Me_ForGymUser_ReturnsUserRolesAndGym(string role)
    {
        var gym = await factory.SeedGymAsync();
        var user = gym.UserInRole(role);
        var client = await factory.CreateClientForAsync(user);

        var me = await client.GetFromJsonAsync<MeResponse>("/me", Ct);

        Assert.Equal(user.Id, me!.UserId);
        Assert.Equal(user.DisplayName, me.DisplayName);
        Assert.Equal([role], me.Roles);
        Assert.Equal(new GymResponse(gym.Id, gym.Name), me.Gym);
    }

    [Fact]
    public async Task Me_ForPlatformAdmin_ReturnsAdminRoleAndNoGym()
    {
        var client = await factory.CreateClientForAdminAsync();

        var response = await client.GetAsync("/me", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(["platform-admin"], me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(JsonValueKind.Null, me.GetProperty("gym").ValueKind);
    }

    // --- Gym isolation ---

    [Fact]
    public async Task Me_ForUserOfGymA_NeverShowsGymB()
    {
        var gymA = await factory.SeedGymAsync();
        var gymB = await factory.SeedGymAsync();
        var client = await factory.CreateClientForAsync(gymA.Owner);

        var body = await client.GetStringAsync("/me", Ct);

        Assert.Contains(gymA.Id.ToString(), body);
        Assert.DoesNotContain(gymB.Id.ToString(), body);
        Assert.DoesNotContain(gymB.Name, body);
    }

    [Fact]
    public async Task GymFilter_WithGymAContext_ReturnsOnlyGymAUsers()
    {
        var gymA = await factory.SeedGymAsync();
        await factory.SeedGymAsync();
        await using var db = factory.CreateDbContext(new GymContext(gymA.Owner.Id, gymA.Owner.DisplayName, new HashSet<string> { Roles.Owner }, gymA.Id));

        var userIds = await db.Users.Select(u => u.Id).ToListAsync(Ct);

        Assert.Equal(
            new[] { gymA.Owner.Id, gymA.Coach.Id, gymA.Client.Id }.Order(),
            userIds.Order());
    }

    [Fact]
    public async Task GymFilter_WithAdminContext_ReturnsNoGymUsers()
    {
        await factory.SeedGymAsync();
        await using var db = factory.CreateDbContext(new GymContext(Guid.NewGuid(), "Platformos administratorius", new HashSet<string> { Roles.PlatformAdmin }, TenantId: null));

        Assert.Empty(await db.Users.ToListAsync(Ct));
    }

    // --- Platform administrator bootstrap ---

    [Fact]
    public async Task AdminBootstrap_CreatesAdminFromConfiguration_AndASecondStartDoesNotDuplicateIt()
    {
        using (var secondStart = factory.WithWebHostBuilder(_ => { }))
        {
            _ = secondStart.Services; // starts a second host on the same database
        }

        await using var db = factory.CreateDbContext(GymContext.Anonymous);
        var admins = await db.Users.IgnoreQueryFilters()
            .Where(u => u.NormalizedEmail == PlatesApiFactory.AdminEmail.ToUpperInvariant())
            .ToListAsync(Ct);

        var admin = Assert.Single(admins);
        Assert.Null(admin.TenantId);
    }

    private async Task<HttpResponseMessage> GetMeWithTokenAsync(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.GetAsync("/me", Ct);
    }

    /// <summary>A token that is valid in every way except the given signing key and expiry.</summary>
    private string CreateToken(SeededUser user, Guid tenantId, string signingKey, DateTime expires)
    {
        var configuration = factory.Services.GetRequiredService<IConfiguration>();
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = configuration["Jwt:Issuer"],
            Audience = configuration["Jwt:Audience"],
            IssuedAt = expires.AddHours(-8),
            NotBefore = expires.AddHours(-8),
            Expires = expires,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = user.Id.ToString(),
                ["name"] = user.DisplayName,
                ["role"] = new[] { user.Role },
                ["tenant_id"] = tenantId.ToString(),
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
        });
    }

    private sealed record MeResponse(Guid UserId, string DisplayName, string[] Roles, GymResponse? Gym);

    private sealed record GymResponse(Guid Id, string Name);
}
