using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Data;

namespace Plates.Api.Accounts;

public static class AccountEndpoints
{
    public const string InvalidCredentials = "Neteisingas el. paštas arba slaptažodis";

    /// <summary>
    /// Checked when the email is unknown, so that a 401 takes as long as for a wrong password
    /// and response timing does not reveal which accounts exist.
    /// </summary>
    private static readonly string DummyPasswordHash = new PasswordHasher<User>().HashPassword(null!, "dummy-password");

    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var accounts = app.MapGroup("").WithTags("Accounts");
        accounts.MapPost("/auth/login", Login).AllowAnonymous().ProducesProblem(StatusCodes.Status401Unauthorized);
        accounts.MapGet("/me", Me).RequireAuthorization();
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> Login(
        LoginRequest request, PlatesDbContext db, UserManager<User> userManager, TokenIssuer tokenIssuer)
    {
        // Trimmed like the email accepted with an Invitation.
        var email = request.Email?.Trim();
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(request.Password))
        {
            return InvalidCredentialsProblem();
        }

        var normalizedEmail = userManager.NormalizeName(email);

        // Gym filter bypass (spec, account decision 6): login is anonymous, and the email is unique across Gyms.
        var user = await db.Users.IgnoreQueryFilters()
            .SingleOrDefaultAsync(u => u.NormalizedUserName == normalizedEmail);

        if (user is null)
        {
            userManager.PasswordHasher.VerifyHashedPassword(null!, DummyPasswordHash, request.Password);
            return InvalidCredentialsProblem();
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            return InvalidCredentialsProblem();
        }

        var (token, expiresAt) = tokenIssuer.Issue(user, await userManager.GetRolesAsync(user));
        return TypedResults.Ok(new LoginResponse(token, expiresAt));
    }

    private static async Task<MeResponse> Me(GymContext gymContext, PlatesDbContext db)
    {
        var gym = gymContext.TenantId is { } tenantId
            ? await db.Gyms.Where(g => g.Id == tenantId).Select(g => new GymResponse(g.Id, g.Name)).SingleOrDefaultAsync()
            : null;

        // The coach is in the client's own Gym, so the gym filter stays on.
        var userId = gymContext.UserId!.Value;
        var coach = await db.Users
            .Where(u => u.Id == userId)
            .SelectMany(u => db.Users.Where(c => c.Id == u.CoachId))
            .Select(c => new CoachResponse(c.Id, c.DisplayName))
            .SingleOrDefaultAsync();

        return new MeResponse(
            userId,
            gymContext.DisplayName,
            gymContext.Roles.Order().ToArray(),
            gym,
            coach);
    }

    private static ProblemHttpResult InvalidCredentialsProblem() =>
        TypedResults.Problem(detail: InvalidCredentials, statusCode: StatusCodes.Status401Unauthorized);
}

public sealed record LoginRequest(string? Email, string? Password);

public sealed record LoginResponse(string Token, DateTimeOffset ExpiresAt);

/// <summary><see cref="Coach"/> is the client's coach; null for every other role.</summary>
public sealed record MeResponse(Guid UserId, string DisplayName, string[] Roles, GymResponse? Gym, CoachResponse? Coach);

public sealed record GymResponse(Guid Id, string Name);

public sealed record CoachResponse(Guid Id, string DisplayName);
