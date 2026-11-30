namespace Plates.Api.Data;

/// <summary>The tenant itself: not gym-owned, so it has no gym filter.</summary>
public class Gym
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public Plan Plan { get; set; } = Plan.UpTo5Clients;
}
