using Microsoft.AspNetCore.Identity;

namespace Plates.Api.Accounts;

public static class Roles
{
    public const string Client = "client";
    public const string Coach = "coach";
    public const string Owner = "owner";
    public const string PlatformAdmin = "platform-admin";

    /// <summary>The roles exist in every environment, seeded by the first migration.</summary>
    internal static readonly IdentityRole<Guid>[] Seed =
    [
        Role("6f1c1a52-0a6c-4c43-9d0e-6a3c2a9e0b01", Client),
        Role("6f1c1a52-0a6c-4c43-9d0e-6a3c2a9e0b02", Coach),
        Role("6f1c1a52-0a6c-4c43-9d0e-6a3c2a9e0b03", Owner),
        Role("6f1c1a52-0a6c-4c43-9d0e-6a3c2a9e0b04", PlatformAdmin),
    ];

    private static IdentityRole<Guid> Role(string id, string name) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        ConcurrencyStamp = id,
    };
}
