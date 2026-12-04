namespace Plates.Api.Data;

/// <summary>
/// A single-use link that lets a person join a Gym in one role (owner with or without coach, coach, or client).
/// The link carries a random token; only its SHA-256 hash is stored.
/// </summary>
public class Invitation : IGymOwned
{
    public Guid Id { get; set; }

    /// <summary>The Gym the invitee joins.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The role(s) the invitee gets; owner and coach together for a self-employed coach.</summary>
    public required string[] Roles { get; set; }

    /// <summary>Who created the Invitation; null for the platform administrator.</summary>
    public Guid? InvitedById { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Pending until accepted or revoked; an expired Invitation stays Pending (expiry is read from <see cref="ExpiresAt"/>).</summary>
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;

    /// <summary>Lower-case hex SHA-256 of the link's token.</summary>
    public required string TokenHash { get; set; }
}

public enum InvitationStatus
{
    Pending,
    Accepted,
    Revoked,
}
