using Microsoft.AspNetCore.Identity;

namespace Plates.Api.Data;

/// <summary>An account. The email is the user name, unique across all Gyms.</summary>
public class User : IdentityUser<Guid>, IGymOwned
{
    public const int MaxDisplayNameLength = 200;

    /// <summary>The only password rule (Identity's <c>Password.RequiredLength</c>; its other rules are off).</summary>
    public const int MinPasswordLength = 8;

    /// <summary>The user's Gym; null only for the platform administrator.</summary>
    public Guid? TenantId { get; set; }

    public required string DisplayName { get; set; }

    /// <summary>The client's coach; null for other roles.</summary>
    public Guid? CoachId { get; set; }

    /// <summary>The client's one active program; null until a coach assigns one, and for other roles.</summary>
    public Guid? ActiveProgramId { get; set; }
}
