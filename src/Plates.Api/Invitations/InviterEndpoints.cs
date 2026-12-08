using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;
using Plates.Api.Gyms;

namespace Plates.Api.Invitations;

/// <summary>The inviter's endpoints: create, list and revoke Invitations of the caller's own Gym.</summary>
public static class InviterEndpoints
{
    public const string RoleCannotBeInvited = "Šios rolės kviesti negalima";
    public const string OnlyPendingCanBeRevoked = "Atšaukti galima tik laukiantį kvietimą";
    public const string CoachOnlyForClient = "Trenerį galima nurodyti tik kviečiant klientą";
    public const string ChooseCoach = "Pasirinkite trenerį";
    public const string CoachNotFound = "Treneris nerastas";

    /// <summary>Maps onto the <c>/invitations</c> group, which has no auth convention: each endpoint sets its own.</summary>
    internal static void MapInviterEndpoints(this RouteGroupBuilder invitations)
    {
        invitations.MapPost("", Create).RequireAnyPermission(InvitableRoles.AnyInvitePermission);
        invitations.MapGet("", List).RequirePermission(Permission.InviteCoaches);
        invitations.MapDelete("/{id:guid}", Revoke).RequirePermission(Permission.InviteCoaches);
    }

    /// <summary>The Plan's client limit is reached; formatted from the Plan's limit.</summary>
    public static string ClientLimitReached(int limit) =>
        $"Pasiekta plano klientų riba ({limit}). Norėdami pakviesti daugiau klientų, pakeiskite planą.";

    /// <summary>
    /// A new Invitation into the caller's Gym (from the JWT only); the body carries the role and, for a client, the
    /// client's coach. Order (spec, step 7 "Owner invitations for clients"): a role that cannot be invited → 400; a role
    /// the caller's permissions do not cover → 403; a <c>coachId</c> for another role → 400; the client's coach
    /// (another coach chosen by a coach who is not an owner → 403; none chosen by an owner without the coach role → 400);
    /// that coach not a coach of the Gym → 400; the Plan's client limit reached → 400; then the insert.
    /// </summary>
    private static async Task<Results<Created<InvitationLinkResponse>, ValidationProblem, ForbidHttpResult, ProblemHttpResult>> Create(
        CreateInvitationRequest request, GymContext gymContext, PlatesDbContext db, InvitationIssuer invitationIssuer,
        TimeProvider timeProvider)
    {
        var role = request.Role;
        if (InvitableRoles.RequiredPermission(role) is not { } required)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["role"] = [RoleCannotBeInvited] });
        }

        if (!RolePermissions.For(gymContext.Roles).Grants(required))
        {
            return TypedResults.Forbid();
        }

        if (request.CoachId is not null && role != Roles.Client)
        {
            return CoachIdProblem(CoachOnlyForClient);
        }

        Guid? coachId = null;
        if (role == Roles.Client)
        {
            var callerId = gymContext.UserId ?? throw new InvalidOperationException("An inviter without a user ID passed the permission check.");
            var callerIsCoach = gymContext.Roles.Contains(Roles.Coach);

            // A coach who is not an owner does not assign clients to other coaches.
            if (callerIsCoach && !gymContext.Roles.Contains(Roles.Owner) && request.CoachId is { } other && other != callerId)
            {
                return TypedResults.Forbid();
            }

            // An owner without the coach role must choose; a caller who is a coach is the coach unless they choose another.
            if (!callerIsCoach && request.CoachId is null)
            {
                return CoachIdProblem(ChooseCoach);
            }

            coachId = request.CoachId ?? callerId;

            // Through the gym filter: another Gym's user is not found, exactly like a missing user or a non-coach.
            if (!await GymCoaches.Of(db).AnyAsync(c => c.Id == coachId))
            {
                return CoachIdProblem(CoachNotFound);
            }
        }

        var tenantId = TenantIdOf(gymContext);

        // Disposed without a commit (over the limit, or an exception), it rolls back and releases the Gym row lock a
        // client Invitation takes below.
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (role == Roles.Client)
        {
            var plan = await LockGymPlanAsync(db, tenantId);
            if (await ClientLimitProblemAsync(db, tenantId, plan, timeProvider.GetUtcNow()) is { } limitReached)
            {
                return limitReached;
            }
        }

        var (invitation, link) = invitationIssuer.Issue(tenantId, [role!], gymContext.UserId);
        invitation.CoachId = coachId;
        db.Invitations.Add(invitation);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        // No Location header: there is no single-Invitation endpoint to point to.
        return TypedResults.Created((string?)null, link);
    }

    private static ValidationProblem CoachIdProblem(string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["coachId"] = [message] });

    /// <summary>
    /// Locks the caller's Gym row (<c>FOR UPDATE</c>, held until the caller's transaction commits or rolls back) and
    /// returns its Plan. A concurrent client Invitation for the same Gym waits here, then counts this one's committed
    /// insert, so two cannot both take the last place. The Plan is read from the locked row, so a concurrent Plan change
    /// waits too.
    /// </summary>
    private static async Task<Plan> LockGymPlanAsync(PlatesDbContext db, Guid tenantId)
    {
        // Not composed further (ToListAsync), so EF Core sends the SQL as written instead of wrapping it in a subquery.
        var locked = await db.Gyms
            .FromSql($"""SELECT * FROM "Gyms" WHERE "Id" = {tenantId} FOR UPDATE""")
            .AsNoTracking()
            .ToListAsync();
        return locked.Single().Plan;
    }

    /// <summary>
    /// The limit error when one more client Invitation would take the Gym past <paramref name="plan"/>'s client limit,
    /// else null. The count goes through the gym filter only.
    /// </summary>
    private static async Task<ProblemHttpResult?> ClientLimitProblemAsync(PlatesDbContext db, Guid tenantId, Plan plan, DateTimeOffset now)
    {
        if (plan.ClientLimit() is not { } limit)
        {
            return null;
        }

        var gym = await db.Gyms.Where(g => g.Id == tenantId).WithClientUsage(db, db.Users, db.Invitations, now).SingleAsync();
        return gym.ClientUsage.Total >= limit
            ? TypedResults.Problem(detail: ClientLimitReached(limit), statusCode: StatusCodes.Status400BadRequest)
            : null;
    }

    /// <summary>
    /// The caller's Gym's pending, unexpired Invitations, newest first. The gym filter alone limits them to the caller's
    /// Gym. The link is not listed: only its token hash is stored.
    /// </summary>
    private static async Task<Ok<InvitationResponse[]>> List(PlatesDbContext db, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var invitations = await db.Invitations
            .Where(Invitation.PendingAt(now))
            .OrderByDescending(i => i.CreatedAt).ThenBy(i => i.Id)
            .Select(i => new InvitationResponse(
                i.Id,
                i.Roles,
                // Read through the gym filter: the administrator (no Gym) is never found, so their Invitations show null.
                db.Users.Where(u => u.Id == i.InvitedById).Select(u => new InviterResponse(u.Id, u.DisplayName)).SingleOrDefault(),
                // The client's coach, as accepting will set it (Invitation.CoachId, else the inviter); null for other roles.
                // Same rule as in InvitationEndpoints.Accept (CoachId ?? InvitedById, client Invitations only): keep the two alike.
                i.Roles.Contains(Roles.Client)
                    ? db.Users.Where(u => u.Id == (i.CoachId ?? i.InvitedById)).Select(u => new CoachResponse(u.Id, u.DisplayName)).SingleOrDefault()
                    : null,
                i.CreatedAt,
                i.ExpiresAt))
            .ToArrayAsync();

        return TypedResults.Ok(invitations.Select(i => i with { Roles = i.Roles.Order().ToArray() }).ToArray());
    }

    /// <summary>
    /// Revokes a pending, unexpired Invitation of the caller's Gym. One conditional update, through the gym filter, so
    /// an Invitation of another Gym is never touched and a concurrent accept cannot also succeed: whichever statement
    /// locks the row first wins, the other updates nothing.
    /// </summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Revoke(Guid id, PlatesDbContext db, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var revoked = await db.Invitations
            .Where(Invitation.PendingAt(now)).Where(i => i.Id == id)
            .ExecuteUpdateAsync(i => i.SetProperty(x => x.Status, InvitationStatus.Revoked));
        if (revoked == 1)
        {
            return TypedResults.NoContent();
        }

        // Another Gym's Invitation is hidden by the filter, exactly like an unknown ID.
        return await db.Invitations.AnyAsync(i => i.Id == id)
            ? TypedResults.Problem(detail: OnlyPendingCanBeRevoked, statusCode: StatusCodes.Status400BadRequest)
            : TypedResults.Problem(detail: InvitationEndpoints.InvitationNotFound, statusCode: StatusCodes.Status404NotFound);
    }

    /// <summary>Only gym users get past the permission checks, and every gym user has a Gym.</summary>
    private static Guid TenantIdOf(GymContext gymContext) =>
        gymContext.TenantId ?? throw new InvalidOperationException("An inviter without a Gym passed the permission check.");
}

/// <summary>
/// No Gym field: the Gym comes only from the caller's JWT. <see cref="CoachId"/>, only with the client role, is the
/// client's coach: required from an owner without the coach role, else the caller by default.
/// </summary>
public sealed record CreateInvitationRequest(string? Role, Guid? CoachId = null);

/// <summary>
/// A listed Invitation; <see cref="InvitedBy"/> is null when the administrator created it, <see cref="Coach"/> is the
/// client's coach of a client Invitation and null for other roles.
/// </summary>
public sealed record InvitationResponse(
    Guid Id, string[] Roles, InviterResponse? InvitedBy, CoachResponse? Coach, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public sealed record InviterResponse(Guid Id, string DisplayName);
