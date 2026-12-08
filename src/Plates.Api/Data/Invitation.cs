using System.Linq.Expressions;

namespace Plates.Api.Data;

/// <summary>
/// A single-use link that lets a person join a Gym in one role (owner with or without coach, coach, or client).
/// The link carries a random token; only its SHA-256 hash is stored.
/// </summary>
public class Invitation : IGymOwned
{
    /// <summary>A SHA-256 hash (32 bytes) in lower-case hex: <see cref="Invitations.InvitationIssuer.Hash"/>.</summary>
    public const int TokenHashLength = 64;

    public Guid Id { get; set; }

    /// <summary>The Gym the invitee joins.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The role(s) the invitee gets; owner and coach together for a self-employed coach.</summary>
    public required string[] Roles { get; set; }

    /// <summary>Who created the Invitation; null for the platform administrator.</summary>
    public Guid? InvitedById { get; set; }

    /// <summary>
    /// The coach a client Invitation's invitee gets: the coach the owner chose, or the inviting coach. Null for other
    /// roles, and for client Invitations created before this column existed, whose coach is <see cref="InvitedById"/>.
    /// </summary>
    public Guid? CoachId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Pending until accepted or revoked; an expired Invitation stays Pending (expiry is read from <see cref="ExpiresAt"/>).</summary>
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;

    /// <summary>Lower-case hex SHA-256 of the link's token, <see cref="TokenHashLength"/> characters.</summary>
    public required string TokenHash { get; set; }

    /// <summary>
    /// The one definition of "still usable" at <paramref name="now"/>: pending (neither accepted nor revoked) and not yet
    /// expired. An Invitation is expired from the moment <c>now &gt;= ExpiresAt</c>.
    /// </summary>
    public static Expression<Func<Invitation, bool>> PendingAt(DateTimeOffset now) =>
        i => i.Status == InvitationStatus.Pending && i.ExpiresAt > now;
}

public enum InvitationStatus
{
    Pending,
    Accepted,
    Revoked,
}
