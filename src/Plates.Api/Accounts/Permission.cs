namespace Plates.Api.Accounts;

/// <summary>What a user may do, granted per role (<see cref="RolePermissions"/>). A user holds the flags of all their roles.</summary>
[Flags]
public enum Permission
{
    None = 0,

    /// <summary>List and create Gyms, change a Gym's Plan (platform administrator).</summary>
    ManageGyms = 1,

    /// <summary>Invite coaches into the own Gym (owner).</summary>
    InviteCoaches = 2,

    /// <summary>Invite clients into the own Gym (coach for themselves; owner for a chosen coach of the Gym).</summary>
    InviteClients = 4,

    /// <summary>See the own Gym's Plan and client count (owner).</summary>
    ViewPlanUsage = 8,

    /// <summary>Create programs and see the own ones (coach).</summary>
    ManagePrograms = 16,

    /// <summary>List the Catalogue exercises (every Gym user; not the platform administrator, who has no Gym).</summary>
    ViewCatalogue = 32,

    /// <summary>Assign an own program to an own client (coach).</summary>
    AssignPrograms = 64,

    /// <summary>See the own current Targets and Records (client).</summary>
    ViewOwnTargets = 128,

    /// <summary>Log an own workout against the own active program (client).</summary>
    LogWorkouts = 256,

    /// <summary>See the own clients with their Stuck count and a client's decisions (coach).</summary>
    ViewClientProgress = 512,
}
