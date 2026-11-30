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
        accounts.MapPost("/auth/login", Login).AllowAnonymous();
        accounts.MapGet("/me", Me).RequireAuthorization();
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> Login(
        LoginRequest request, PlatesDbContext db, UserManager<User> userManager, TokenIssuer tokenIssuer)
    {
        if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return InvalidCredentialsProblem();
        }

        var normalizedEmail = userManager.NormalizeName(request.Email);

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

        return new MeResponse(
            gymContext.UserId!.Value,
            gymContext.DisplayName,
            gymContext.Roles.Order().ToArray(),
            gym);
    }

    private static ProblemHttpResult InvalidCredentialsProblem() =>
        TypedResults.Problem(detail: InvalidCredentials, statusCode: StatusCodes.Status401Unauthorized);
}

public sealed record LoginRequest(string? Email, string? Password);

public sealed record LoginResponse(string Token, DateTimeOffset ExpiresAt);

public sealed record MeResponse(Guid UserId, string DisplayName, string[] Roles, GymResponse? Gym);

public sealed record GymResponse(Guid Id, string Name);
