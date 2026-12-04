using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Plates.Api.Data;

namespace Plates.Api.Invitations;

/// <summary>Creates Invitations with a random link token, of which only the hash is stored.</summary>
public sealed class InvitationIssuer(TimeProvider timeProvider, IOptions<InvitationSettings> settings)
{
    public static readonly TimeSpan ValidFor = TimeSpan.FromDays(7);

    /// <summary>
    /// A new pending Invitation into <paramref name="tenantId"/> and its link. The caller adds the Invitation to the
    /// context and saves it; the token exists only in the returned link.
    /// </summary>
    public (Invitation Invitation, InvitationLinkResponse Link) Issue(Guid tenantId, string[] roles, Guid? invitedById)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = timeProvider.GetUtcNow();
        var invitation = new Invitation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Roles = roles,
            InvitedById = invitedById,
            CreatedAt = now,
            ExpiresAt = now + ValidFor,
            TokenHash = Hash(token),
        };

        var link = $"{settings.Value.BaseUrl.TrimEnd('/')}/invite/{token}";
        return (invitation, new InvitationLinkResponse(invitation.Id, roles, invitation.ExpiresAt, link));
    }

    /// <summary>
    /// Lower-case hex SHA-256 of the token (<see cref="Invitation.TokenHashLength"/> characters, the column length);
    /// the only form in which a token is stored or looked up.
    /// </summary>
    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

public sealed record InvitationLinkResponse(Guid Id, string[] Roles, DateTimeOffset ExpiresAt, string Link);
