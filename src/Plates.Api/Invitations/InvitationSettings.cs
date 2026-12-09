namespace Plates.Api.Invitations;

/// <summary>The <c>Invitations</c> configuration section.</summary>
public sealed class InvitationSettings
{
    public const string Section = "Invitations";

    /// <summary>
    /// Where the Angular client runs. A link is <c>{BaseUrl}/invite/{token}</c>, the client's public accept page
    /// (step 7 slice 05), which looks the Invitation up and accepts it through the two anonymous endpoints.
    /// </summary>
    public string BaseUrl { get; set; } = "";
}
