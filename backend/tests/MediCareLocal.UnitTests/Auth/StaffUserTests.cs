using MediCareLocal.Domain.Auth;

namespace MediCareLocal.UnitTests.Auth;

public sealed class StaffUserTests
{
    private const string Id = "65f0c0ffee65f0c0ffee65f1";

    [Theory]
    [InlineData(UserRole.Patient, null, null)]
    [InlineData(UserRole.ClinicAdmin, null, null)]
    [InlineData(UserRole.FrontDesk, null, "d")]
    [InlineData(UserRole.Doctor, "c", null)]
    [InlineData(UserRole.Doctor, "c", "d")]
    [InlineData(UserRole.Admin, "c", null)]
    [InlineData(UserRole.RootAdmin, null, null, "admin.audit")]
    [InlineData(UserRole.Admin, null, null, "admin.everything")]
    public void Invite_WithAScopeThatDoesNotFitTheRole_Throws(
        UserRole role, string? clinicId, string? doctorId, params string[] permissions) =>
        Assert.Throws<ArgumentException>(() => Invite(role, new StaffScope(clinicId, doctorId, permissions)));

    [Fact]
    public void LogIn_WithoutTheSecondFactorOfTheRole_Throws()
    {
        var admin = Invite(UserRole.ClinicAdmin, StaffScope.OfClinic("c"));
        admin.SetPassword("hash");

        Assert.Throws<InvalidOperationException>(() => admin.LogIn(totpStep: null));
        Assert.Throws<InvalidOperationException>(() => admin.LogIn(totpStep: 5));
    }

    [Fact]
    public void LogIn_WhenSuspended_ThrowsUntilTheAccountIsRestored()
    {
        var user = Invite(UserRole.FrontDesk, StaffScope.OfClinic("c"));
        user.SetPassword("hash");

        user.Suspend();
        Assert.Throws<InvalidOperationException>(() => user.LogIn(totpStep: null));

        user.Restore();
        user.LogIn(totpStep: null);
    }

    [Fact]
    public void ChangePermissions_IsForAdminsAndKnownPermissionsOnly()
    {
        var admin = Invite(UserRole.Admin, StaffScope.OfAdmin([AdminPermissions.Audit]));

        Assert.True(admin.ChangePermissions([AdminPermissions.Support, AdminPermissions.Approve]));
        Assert.Equal([AdminPermissions.Approve, AdminPermissions.Support], admin.Scope.Permissions);
        Assert.Throws<ArgumentException>(() => admin.ChangePermissions(["admin.everything"]));
        Assert.False(Invite(UserRole.RootAdmin, StaffScope.Platform).ChangePermissions([]));
        Assert.False(Invite(UserRole.ClinicAdmin, StaffScope.OfClinic("c")).ChangePermissions([AdminPermissions.Audit]));
    }

    [Fact]
    public void ResetTotp_AlsoEndsThePassword_AndNeedsASecondFactor()
    {
        var user = Invite(UserRole.ClinicAdmin, StaffScope.OfClinic("c"));
        user.SetPassword("hash");
        Assert.False(user.ResetTotp("unknown"));
        Assert.Equal("hash", user.PasswordHash);

        user.StartTotp("secret");
        user.ConfirmTotp(DateTime.UnixEpoch);
        Assert.True(user.ResetTotp("unknown"));

        Assert.Equal("unknown", user.PasswordHash);
        Assert.False(user.HasTotp);
        Assert.False(user.MayHaveSession);
        Assert.False(user.ResetTotp("other"));
        Assert.True(user.ResetTotp("other", mayRepeat: true));
        Assert.False(Invite(UserRole.RootAdmin, StaffScope.Platform).ResetTotp("other", mayRepeat: true));
        user.StartTotp("another secret");
    }

    private static StaffUser Invite(UserRole role, StaffScope scope) => StaffUser.Invite(Id, "staff@example.com", role, scope);
}
