namespace Plates.Api.Invitations;

/// <summary>The <c>Invitations</c> configuration section.</summary>
public sealed class InvitationSettings
{
    public const string Section = "Invitations";

    /// <summary>
    /// Where the Angular client runs. A link is <c>{BaseUrl}/invite/{token}</c>; the Angular accept page is deferred
    /// on the lean path, so until then the Invitation is accepted through the API (slice 09).
    /// </summary>
    public string BaseUrl { get; set; } = "";
}
