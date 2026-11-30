namespace Plates.Api.Data;

/// <summary>A Gym's subscription level; it sets how many clients the Gym may have.</summary>
public enum Plan
{
    /// <summary>Up to 5 clients. Every new Gym starts here.</summary>
    UpTo5Clients,

    /// <summary>Up to 30 clients.</summary>
    UpTo30Clients,

    /// <summary>No client limit.</summary>
    Unlimited,
}
