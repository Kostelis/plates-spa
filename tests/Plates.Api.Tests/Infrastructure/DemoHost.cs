using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Demo;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// The API on one database of <see cref="DemoDatabaseServer"/>, in the given environment, with <c>DemoData:Password</c>
/// set to <paramref name="password"/> (blank when null). Its clock is frozen 30 s before the real time from construction,
/// so <see cref="StartedAt"/> is the startup time the seeder sees and a workout submitted later is the later one. Two hosts
/// on one connection string are two startups on the same database.
/// </summary>
public sealed class DemoHost : WebApplicationFactory<Program>
{
    private const string JwtSigningKey = "test-signing-key-that-is-at-least-32-bytes-long";

    private readonly string _connectionString;
    private readonly string _environment;
    private readonly string? _password;

    public DemoHost(string connectionString, string environment, string? password)
    {
        _connectionString = connectionString;
        _environment = environment;
        _password = password;
        Clock.Freeze(TimeSpan.FromSeconds(-30), out var startedAt);
        StartedAt = startedAt;
    }

    public TestClock Clock { get; } = new();

    public LogCapture Logs { get; } = new();

    /// <summary>The clock's time at startup, until a test freezes it again.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>Starts the host (migrations, bootstraps, the seeder) if it has not started yet.</summary>
    public void Start() => _ = Services;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.UseSetting("ConnectionStrings:Plates", _connectionString);
        builder.UseSetting("Jwt:SigningKey", JwtSigningKey);
        builder.UseSetting("PlatformAdmin:Email", PlatesApiFactory.AdminEmail);
        builder.UseSetting("PlatformAdmin:Password", PlatesApiFactory.AdminPassword);
        builder.UseSetting(DemoDataSeeder.PasswordSetting, _password ?? "");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    /// <summary>An HttpClient that sends the demo user's JWT, obtained with the configured password.</summary>
    public async Task<HttpClient> LoginAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/auth/login", new { email, password = _password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    /// <summary>A database context on this host's database that sees no Gym; read with <c>IgnoreQueryFilters()</c>.</summary>
    public PlatesDbContext CreateDbContext() => CreateDbContext(_connectionString);

    public static PlatesDbContext CreateDbContext(string connectionString) =>
        new(new DbContextOptionsBuilder<PlatesDbContext>().UseNpgsql(connectionString).Options, GymContext.Anonymous);
}
