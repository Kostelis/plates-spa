namespace Plates.Api.Data;

/// <summary>
/// Marks an entity that belongs to one Gym. The entity must have a <c>TenantId</c> property
/// (<see cref="Guid"/> or nullable <see cref="Guid"/>); <see cref="PlatesDbContext"/> then gives it the gym filter.
/// </summary>
public interface IGymOwned;
