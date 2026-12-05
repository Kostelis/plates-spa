using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;
using Plates.Api.Data;

namespace Plates.Api.Invitations;

/// <summary>The inviter's endpoints: create, list and revoke Invitations of the caller's own Gym.</summary>
public static class InviterEndpoints
{
    public const string RoleCannotBeInvited = "Šios rolės kviesti negalima";
    public const string OnlyPendingCanBeRevoked = "Atšaukti galima tik laukiantį kvietimą";

    /// <summary>Maps onto the <c>/invitations</c> group, which has no auth convention: each endpoint sets its own.</summary>
    internal static void MapInviterEndpoints(this RouteGroupBuilder invitations)
    {
        invitations.MapPost("", Create).RequireAnyPermission(InvitableRoles.AnyInvitePermission);
        invitations.MapGet("", List).RequirePermission(Permission.InviteCoaches);
        invitations.MapDelete("/{id:guid}", Revoke).RequirePermission(Permission.InviteCoaches);
    }

    /// <summary>
    /// A new Invitation into the caller's Gym (from the JWT only); the body carries just the role. Order: a role that
    /// cannot be invited → 400; a role the caller's permissions do not cover → 403; then the insert.
    /// </summary>
    private static async Task<Results<Created<InvitationLinkResponse>, ValidationProblem, ForbidHttpResult>> Create(
        CreateInvitationRequest request, GymContext gymContext, PlatesDbContext db, InvitationIssuer invitationIssuer)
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

        var (invitation, link) = invitationIssuer.Issue(TenantIdOf(gymContext), [role!], gymContext.UserId);
        db.Invitations.Add(invitation);
        await db.SaveChangesAsync();

        // No Location header: there is no single-Invitation endpoint to point to.
        return TypedResults.Created((string?)null, link);
    }

    /// <summary>
    /// The caller's Gym's pending, unexpired Invitations, newest first. The gym filter alone limits them to the caller's
    /// Gym. The link is not listed: only its token hash is stored.
    /// </summary>
    private static async Task<Ok<InvitationResponse[]>> List(PlatesDbContext db, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var invitations = await db.Invitations
            .Where(i => i.Status == InvitationStatus.Pending && i.ExpiresAt > now)
            .OrderByDescending(i => i.CreatedAt).ThenBy(i => i.Id)
            .Select(i => new InvitationResponse(
                i.Id,
                i.Roles,
                // Read through the gym filter: the administrator (no Gym) is never found, so their Invitations show null.
                db.Users.Where(u => u.Id == i.InvitedById).Select(u => new InviterResponse(u.Id, u.DisplayName)).SingleOrDefault(),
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
            .Where(i => i.Id == id && i.Status == InvitationStatus.Pending && i.ExpiresAt > now)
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

/// <summary>No Gym field: the Gym comes only from the caller's JWT.</summary>
public sealed record CreateInvitationRequest(string? Role);

/// <summary>A listed Invitation; <see cref="InvitedBy"/> is null when the administrator created it.</summary>
public sealed record InvitationResponse(
    Guid Id, string[] Roles, InviterResponse? InvitedBy, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public sealed record InviterResponse(Guid Id, string DisplayName);
