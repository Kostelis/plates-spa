namespace Plates.Api.Data;

/// <summary>The tenant itself: not gym-owned, so it has no gym filter.</summary>
public class Gym
{
    public const int MaxNameLength = 200;

    public Guid Id { get; set; }

    /// <summary>Not unique: two Gyms may share a name.</summary>
    public required string Name { get; set; }

    public Plan Plan { get; set; } = Plan.UpTo5Clients;
}
