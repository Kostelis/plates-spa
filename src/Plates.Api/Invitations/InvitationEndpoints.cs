using System.Net.Mail;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plates.Api.Accounts;
using Plates.Api.Data;

namespace Plates.Api.Invitations;

/// <summary>
/// The invitee's endpoints: look up an Invitation link and accept it, both anonymous. The inviter's endpoints share
/// the <c>/invitations</c> group (<see cref="InviterEndpoints"/>).
/// </summary>
public static class InvitationEndpoints
{
    public const string InvitationNotFound = "Kvietimas nerastas";
    public const string InvitationExpired = "Kvietimo galiojimas baigėsi";
    public const string InvitationAccepted = "Kvietimas jau panaudotas";
    public const string InvitationRevoked = "Kvietimas atšauktas";
    public const string NameRequired = "Įveskite vardą";
    public const string InvalidEmail = "Neteisingas el. pašto adresas";
    public const string EmailInUse = "Šis el. paštas jau naudojamas";
    public static readonly string PasswordTooShort = $"Slaptažodis turi būti bent {User.MinPasswordLength} simbolių";
    public static readonly string NameTooLong = $"Vardas negali būti ilgesnis nei {User.MaxDisplayNameLength} simbolių";

    /// <summary>Identity's <c>UserName</c>/<c>Email</c> column length.</summary>
    private const int MaxEmailLength = 256;

    /// <summary>Identity's unique index on <c>NormalizedUserName</c>; the user name is the email.</summary>
    private const string UserNameIndex = "UserNameIndex";

    public static void MapInvitationEndpoints(this IEndpointRouteBuilder app)
    {
        // No auth convention on the group: AllowAnonymous overrides any authorization requirement, so it goes on the
        // two token endpoints only, and the inviter's endpoints set their own permission.
        var invitations = app.MapGroup("/invitations").WithTags("Invitations");
        invitations.MapGet("/{token}", Lookup).AllowAnonymous();
        invitations.MapPost("/{token}/accept", Accept).AllowAnonymous();
        invitations.MapInviterEndpoints();
    }

    /// <summary>Which Gym and role(s) the link is for and until when it is valid.</summary>
    private static async Task<Results<Ok<InvitationLookupResponse>, ProblemHttpResult>> Lookup(
        string token, PlatesDbContext db, TimeProvider timeProvider)
    {
        var hash = InvitationIssuer.Hash(token);

        // Gym filter bypass (spec, account decision 6): the invitee is anonymous and has no Gym yet;
        // the Invitation, found by its token hash, names the Gym.
        var found = await db.Invitations.IgnoreQueryFilters()
            .Where(i => i.TokenHash == hash)
            .Select(i => new { Invitation = i, GymName = db.Gyms.Where(g => g.Id == i.TenantId).Select(g => g.Name).Single() })
            .SingleOrDefaultAsync();

        if (found is null)
        {
            return NotFoundProblem();
        }

        if (UnusableProblem(found.Invitation, timeProvider.GetUtcNow()) is { } unusable)
        {
            return unusable;
        }

        return TypedResults.Ok(new InvitationLookupResponse(found.GymName, found.Invitation.Roles.Order().ToArray(), found.Invitation.ExpiresAt));
    }

    /// <summary>
    /// Creates the invitee's user in the Invitation's Gym with its role(s) and signs them in. The Gym comes only from
    /// the Invitation; the body has no Gym field and anything extra in it is ignored.
    /// </summary>
    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult, ValidationProblem>> Accept(
        string token, AcceptInvitationRequest request, PlatesDbContext db, UserManager<User> userManager,
        TokenIssuer tokenIssuer, TimeProvider timeProvider)
    {
        var hash = InvitationIssuer.Hash(token);

        // Gym filter bypass (spec, account decision 6): the invitee is anonymous and has no Gym yet.
        var invitation = await db.Invitations.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(i => i.TokenHash == hash);
        if (invitation is null)
        {
            return NotFoundProblem();
        }

        var now = timeProvider.GetUtcNow();
        if (UnusableProblem(invitation, now) is { } unusable)
        {
            return unusable;
        }

        var name = request.Name?.Trim() ?? "";
        var email = request.Email?.Trim() ?? "";
        var password = request.Password ?? "";

        var errors = await ValidateAsync(name, email, password, db, userManager);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        // Gym filter bypass (accept), and the single-use guarantee: only a pending, unexpired row is updated
        // (Invitation.PendingAt). A second accept of the same token waits on this row's lock, then sees Accepted and
        // updates nothing. PendingAt's expiry condition is redundant with the state check above by design: it keeps the
        // guarantee in this one statement.
        var claimed = await db.Invitations.IgnoreQueryFilters()
            .Where(Invitation.PendingAt(now)).Where(i => i.Id == invitation.Id)
            .ExecuteUpdateAsync(i => i.SetProperty(x => x.Status, InvitationStatus.Accepted));
        if (claimed != 1)
        {
            await transaction.RollbackAsync();
            var current = await db.Invitations.IgnoreQueryFilters().AsNoTracking().SingleAsync(i => i.Id == invitation.Id);
            return UnusableProblem(current, now) ?? AcceptedProblem();
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = name,
            TenantId = invitation.TenantId,
            // A client's coach is the one on the Invitation, else the inviter: Invitations created before CoachId
            // existed (step 7 spec, owner invitations for clients). Same rule as the coach in InviterEndpoints.List
            // (CoachId ?? InvitedById, client Invitations only): keep the two alike.
            CoachId = invitation.Roles.Contains(Roles.Client) ? invitation.CoachId ?? invitation.InvitedById : null,
        };
        try
        {
            EnsureSucceeded(await userManager.CreateAsync(user, password));
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: UserNameIndex,
                                          })
        {
            // A concurrent accept took the email after the check above. PostgreSQL has aborted the transaction,
            // so roll back first; the Invitation stays pending.
            await transaction.RollbackAsync();
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["email"] = [EmailInUse] });
        }

        EnsureSucceeded(await userManager.AddToRolesAsync(user, invitation.Roles));
        await transaction.CommitAsync();

        var (jwt, expiresAt) = tokenIssuer.Issue(user, invitation.Roles);
        return TypedResults.Ok(new LoginResponse(jwt, expiresAt));
    }

    /// <summary>Every field error at once, keyed <c>name</c>, <c>email</c> and <c>password</c>; empty when all are valid.</summary>
    private static async Task<Dictionary<string, string[]>> ValidateAsync(
        string name, string email, string password, PlatesDbContext db, UserManager<User> userManager)
    {
        var errors = new Dictionary<string, string[]>();
        if (name.Length == 0)
        {
            errors["name"] = [NameRequired];
        }
        else if (name.Length > User.MaxDisplayNameLength)
        {
            errors["name"] = [NameTooLong];
        }

        if (!IsValidEmail(email))
        {
            errors["email"] = [InvalidEmail];
        }
        else
        {
            var normalizedEmail = userManager.NormalizeName(email);

            // Gym filter bypass (accept, email check): emails are unique across all Gyms, so users of every Gym and
            // the administrator (no Gym) are checked. A concurrent accept with the same email is caught later by
            // the unique user name index.
            if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedUserName == normalizedEmail))
            {
                errors["email"] = [EmailInUse];
            }
        }

        if (password.Length < User.MinPasswordLength)
        {
            errors["password"] = [PasswordTooShort];
        }

        return errors;
    }

    /// <summary>A plain address (no display name) that fits Identity's 256-character column.</summary>
    private static bool IsValidEmail(string email) =>
        email.Length <= MaxEmailLength &&
        MailAddress.TryCreate(email, out var address) &&
        address.Address == email;

    /// <summary>The endpoint checks every rule first, so Identity failing here is a bug, not a user error.</summary>
    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Identity rejected an accepted invitation: " + string.Join("; ", result.Errors.Select(e => e.Code)));
        }
    }

    /// <summary>
    /// Why the Invitation can no longer be accepted (409 or 410), or null while it is pending and unexpired. The in-memory
    /// form of <see cref="Invitation.PendingAt"/>, which it must match (expired from <c>now &gt;= ExpiresAt</c>); it stays
    /// separate because it tells accepted, revoked and expired apart.
    /// </summary>
    private static ProblemHttpResult? UnusableProblem(Invitation invitation, DateTimeOffset now) => invitation.Status switch
    {
        InvitationStatus.Accepted => AcceptedProblem(),
        InvitationStatus.Revoked => TypedResults.Problem(detail: InvitationRevoked, statusCode: StatusCodes.Status410Gone),
        _ when now >= invitation.ExpiresAt => TypedResults.Problem(detail: InvitationExpired, statusCode: StatusCodes.Status410Gone),
        _ => null,
    };

    private static ProblemHttpResult AcceptedProblem() =>
        TypedResults.Problem(detail: InvitationAccepted, statusCode: StatusCodes.Status409Conflict);

    private static ProblemHttpResult NotFoundProblem() =>
        TypedResults.Problem(detail: InvitationNotFound, statusCode: StatusCodes.Status404NotFound);
}

/// <summary>No Gym field: the Gym comes only from the Invitation.</summary>
public sealed record AcceptInvitationRequest(string? Name, string? Email, string? Password);

public sealed record InvitationLookupResponse(string GymName, string[] Roles, DateTimeOffset ExpiresAt);
