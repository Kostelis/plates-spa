using Plates.Api.Accounts;

namespace Plates.Api.Tests;

public class PermissionTests
{
    [Theory]
    [InlineData("platform-admin", Permission.ManageGyms)]
    [InlineData("owner", Permission.InviteCoaches | Permission.ViewPlanUsage | Permission.ViewCatalogue)]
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
        Assert.False(RolePermissions.For(["owner"]).Grants(inviteAnyone));
    }
}
