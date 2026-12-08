using Plates.Api.Accounts;

namespace Plates.Api.Tests;

public class PermissionTests
{
    [Theory]
    [InlineData("platform-admin", Permission.ManageGyms)]
    // InviteClients follows from step 7 slice 02 (owner gains InviteClients, author's consent 2026-12-08).
    [InlineData("owner", Permission.InviteCoaches | Permission.ViewPlanUsage | Permission.ViewCatalogue | Permission.InviteClients)]
    [InlineData("coach", Permission.InviteClients | Permission.ManagePrograms | Permission.ViewCatalogue | Permission.AssignPrograms | Permission.ViewClientProgress)]
    [InlineData("client", Permission.ViewCatalogue | Permission.ViewOwnTargets | Permission.LogWorkouts)]
    public void EachRoleGetsItsFlags(string role, Permission expected)
    {
        Assert.Equal(expected, RolePermissions.For([role]));
    }

    [Fact]
    public void AUserWithSeveralRolesGetsTheFlagsOfEach()
    {
        Assert.Equal(
            Permission.InviteCoaches | Permission.ViewPlanUsage | Permission.InviteClients | Permission.ManagePrograms | Permission.ViewCatalogue
                | Permission.AssignPrograms | Permission.ViewClientProgress,
            RolePermissions.For(["owner", "coach"]));
    }

    [Fact]
    public void AGrantedFlagSatisfiesItsRequirement()
    {
        var owner = RolePermissions.For(["owner"]);

        Assert.True(owner.Grants(Permission.InviteCoaches));
    }

    [Fact]
    public void AMissingFlagIsRefused()
    {
        var coach = RolePermissions.For(["coach"]);

        Assert.False(coach.Grants(Permission.ManageGyms));
    }

    [Fact]
    public void ACombinedRequirementNeedsEveryFlag()
    {
        const Permission inviteAnyone = Permission.InviteCoaches | Permission.InviteClients;

        Assert.True(RolePermissions.For(["owner", "coach"]).Grants(inviteAnyone));
        // Follows from step 7 slice 02 (owner gains InviteClients, author's consent 2026-12-08).
        Assert.False(RolePermissions.For(["owner"]).Grants(Permission.InviteCoaches | Permission.ManagePrograms));
    }
}
