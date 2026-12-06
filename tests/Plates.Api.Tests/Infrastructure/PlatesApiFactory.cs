using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Invitations;
using Testcontainers.PostgreSql;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// The API on a real PostgreSQL in Docker. One container per test collection; tests isolate
/// themselves by seeding their own Gyms with unique names and emails.
/// </summary>
public sealed class PlatesApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@plates.test";
    public const string AdminPassword = "Admin-password-1";
    public const string UserPassword = "User-password-1";
    private const string JwtSigningKey = "test-signing-key-that-is-at-least-32-bytes-long";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    /// <summary>The API's <see cref="TimeProvider"/>: the real time unless a test freezes it.</summary>
    public TestClock Clock { get; } = new();

    /// <summary>Holds the API's matching database commands while a parallel test has it armed.</summary>
    public CommandGate Gate { get; } = new();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Plates", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", JwtSigningKey);
        builder.UseSetting("PlatformAdmin:Email", AdminEmail);
        builder.UseSetting("PlatformAdmin:Password", AdminPassword);
        builder.UseSetting("DemoData:Password", "");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.ConfigureDbContext<PlatesDbContext>(options => options.AddInterceptors(Gate));
        });
    }

    /// <summary>A database context that sees the data as the given gym context would.</summary>
    public PlatesDbContext CreateDbContext(GymContext gymContext) =>
        new(new DbContextOptionsBuilder<PlatesDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options, gymContext);

    /// <summary>Seeds a Gym with an owner, a coach and a client directly through the database.</summary>
    public async Task<SeededGym> SeedGymAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var gym = new Gym { Id = Guid.NewGuid(), Name = $"Gym {suffix}" };

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatesDbContext>();
        db.Gyms.Add(gym);
        await db.SaveChangesAsync();

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var owner = await CreateUserAsync(userManager, gym.Id, $"owner-{suffix}@plates.test", "Owner " + suffix, Roles.Owner, coachId: null);
        var coach = await CreateUserAsync(userManager, gym.Id, $"coach-{suffix}@plates.test", "Coach " + suffix, Roles.Coach, coachId: null);
        var client = await CreateUserAsync(userManager, gym.Id, $"client-{suffix}@plates.test", "Client " + suffix, Roles.Client, coachId: coach.Id);

        return new SeededGym(gym.Id, gym.Name, owner, coach, client);
    }

    /// <summary>Adds one more client, coached by the Gym's coach, to a seeded Gym.</summary>
    public async Task<SeededUser> AddClientAsync(SeededGym gym)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        return await CreateUserAsync(userManager, gym.Id, $"client-{suffix}@plates.test", "Client " + suffix, Roles.Client, gym.Coach.Id);
    }

    /// <summary>Adds one more coach to a seeded Gym.</summary>
    public async Task<SeededUser> AddCoachAsync(SeededGym gym)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        return await CreateUserAsync(userManager, gym.Id, $"coach-{suffix}@plates.test", "Coach " + suffix, Roles.Coach, coachId: null);
    }

    /// <summary>Gives a seeded user one more role, e.g. the owner the coach role; their next JWT carries it.</summary>
    public async Task AddRoleAsync(SeededUser seeded, string role)
    {
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var db = scope.ServiceProvider.GetRequiredService<PlatesDbContext>();
        var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == seeded.Id);
        EnsureSucceeded(await userManager.AddToRoleAsync(user, role));
    }

    /// <summary>
    /// Seeds a pending Invitation into a Gym through the real <see cref="InvitationIssuer"/> and returns the link's
    /// token. <paramref name="adjust"/> changes it before saving (e.g. expired, accepted or revoked).
    /// Reaches states and inviters that <c>POST /invitations</c> cannot produce.
    /// </summary>
    public async Task<string> SeedInvitationAsync(Guid gymId, string[] roles, Guid? invitedById, Action<Invitation>? adjust = null)
    {
        using var scope = Services.CreateScope();
        var (invitation, link) = scope.ServiceProvider.GetRequiredService<InvitationIssuer>().Issue(gymId, roles, invitedById);
        adjust?.Invoke(invitation);

        var db = scope.ServiceProvider.GetRequiredService<PlatesDbContext>();
        db.Invitations.Add(invitation);
        await db.SaveChangesAsync();
        return link.Link.Split('/')[^1];
    }

    /// <summary>An HttpClient that sends the user's JWT, obtained from <c>POST /auth/login</c>.</summary>
    public Task<HttpClient> CreateClientForAsync(SeededUser user) => CreateClientAsync(user.Email, user.Password);

    /// <summary>An HttpClient that sends the platform administrator's JWT.</summary>
    public Task<HttpClient> CreateClientForAdminAsync() => CreateClientAsync(AdminEmail, AdminPassword);

    private async Task<HttpClient> CreateClientAsync(string email, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    private static async Task<SeededUser> CreateUserAsync(
        UserManager<User> userManager, Guid tenantId, string email, string displayName, string role, Guid? coachId)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = displayName,
            TenantId = tenantId,
            CoachId = coachId,
        };
        EnsureSucceeded(await userManager.CreateAsync(user, UserPassword));
        EnsureSucceeded(await userManager.AddToRoleAsync(user, role));
        return new SeededUser(user.Id, email, UserPassword, displayName, role);
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }
}

public sealed record SeededUser(Guid Id, string Email, string Password, string DisplayName, string Role);

public sealed record SeededGym(Guid Id, string Name, SeededUser Owner, SeededUser Coach, SeededUser Client)
{
    public SeededUser UserInRole(string role) => role switch
    {
        Roles.Owner => Owner,
        Roles.Coach => Coach,
        Roles.Client => Client,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
    };
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<PlatesApiFactory>
{
    public const string Name = "API";
}
