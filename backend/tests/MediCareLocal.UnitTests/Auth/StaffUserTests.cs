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

    private static StaffUser Invite(UserRole role, StaffScope scope) => StaffUser.Invite(Id, "staff@example.com", role, scope);
}
