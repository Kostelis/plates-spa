using Npgsql;
using Testcontainers.PostgreSql;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// A PostgreSQL container of its own for the demo seeding tests. The seeder runs only when no Gym exists, and the shared
/// <see cref="PlatesApiFactory"/> database holds other tests' Gyms, so every demo test gets a fresh, empty database here.
/// </summary>
public sealed class DemoDatabaseServer : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    /// <summary>Creates a new empty database on the container and returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = "demo_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
        await command.ExecuteNonQueryAsync();
        return new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = name }.ConnectionString;
    }
}
