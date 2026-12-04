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

public static class PlanExtensions
{
    /// <summary>How many clients the Plan allows; null for no limit.</summary>
    public static int? ClientLimit(this Plan plan) => plan switch
    {
        Plan.UpTo5Clients => 5,
        Plan.UpTo30Clients => 30,
        Plan.Unlimited => null,
        _ => throw new ArgumentOutOfRangeException(nameof(plan), plan, null),
    };
}
