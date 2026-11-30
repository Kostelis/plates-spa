using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Data;

namespace Plates.Api.Accounts;

/// <summary>Creates the platform administrator at startup from configuration, once.</summary>
public static class PlatformAdminBootstrap
{
    public static async Task EnsurePlatformAdminAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(PlatformAdminBootstrap));
        var email = configuration["PlatformAdmin:Email"];
        var password = configuration["PlatformAdmin:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("PlatformAdmin:Email or PlatformAdmin:Password is not configured; no platform administrator created");
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<PlatesDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var normalizedEmail = userManager.NormalizeName(email);

        // Gym filter bypass: the administrator has no Gym, and a null Gym matches no user row.
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedUserName == normalizedEmail))
        {
            return;
        }

        var admin = new User { Id = Guid.NewGuid(), UserName = email, Email = email, DisplayName = "Platformos administratorius" };
        var result = await userManager.CreateAsync(admin, password);
        if (result.Succeeded)
        {
            result = await userManager.AddToRoleAsync(admin, Roles.PlatformAdmin);
        }

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create the platform administrator: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        logger.LogInformation("Platform administrator {Email} created", email);
    }
}
