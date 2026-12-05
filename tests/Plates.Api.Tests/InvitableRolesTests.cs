using Plates.Api.Accounts;
using Plates.Api.Invitations;

namespace Plates.Api.Tests;

public class InvitableRolesTests
{
    [Fact]
    public void InvitingACoachNeedsInviteCoaches()
    {
        Assert.Equal(Permission.InviteCoaches, InvitableRoles.RequiredPermission("coach"));
    }

    [Fact]
    public void InvitingAClientNeedsInviteClients()
    {
        Assert.Equal(Permission.InviteClients, InvitableRoles.RequiredPermission("client"));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("platform-admin")]
    [InlineData("Coach")]
    [InlineData("nonsense")]
    [InlineData("")]
    [InlineData(null)]
    public void OwnerAdministratorAndUnknownRolesCannotBeInvited(string? role)
    {
        Assert.Null(InvitableRoles.RequiredPermission(role));
    }

    [Fact]
    public void AnyInvitePermission_LetsAnOwnerThroughAndStopsAClient()
    {
        Assert.NotEqual(Permission.None, RolePermissions.For(["owner"]) & InvitableRoles.AnyInvitePermission);
        Assert.Equal(Permission.None, RolePermissions.For(["client"]) & InvitableRoles.AnyInvitePermission);
    }
}
