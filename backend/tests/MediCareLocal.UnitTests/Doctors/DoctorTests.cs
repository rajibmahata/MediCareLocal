using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.UnitTests.Doctors;

public sealed class DoctorTests
{
    private const string Id = "65f0c0ffee65f0c0ffee65d1";
    private const string ClinicId = "65f0c0ffee65f0c0ffee65c1";
    private const string StaffId = "65f0c0ffee65f0c0ffee65a1";

    private static readonly DateTime Now = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DoctorProfile Profile = new() { ExperienceYears = 5 };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    [InlineData("\u200B\u00A0")]
    [InlineData("--")]
    public void Registration_WithoutANumberOrACouncil_CannotExist(string? blank)
    {
        Assert.Null(MedicalRegistration.Of(blank, "WBMC"));
        Assert.Null(MedicalRegistration.Of("12345", blank));
    }

    [Theory]
    [InlineData("WB 12345", "West Bengal Medical Council")]
    [InlineData("  wb12345 ", "west bengal  medical council")]
    [InlineData("WB-12345", "West-Bengal Medical Council.")]
    [InlineData("WB/123 45", "WEST BENGAL MEDICAL COUNCIL")]
    [InlineData("W\u200BB\u00A012345", "West Bengal Medical Council")]
    [InlineData("ＷＢ１２３４５", "West Bengal Medical Council")]
    [InlineData("WB ১২৩৪৫", "West Bengal Medical Council")]
    public void RegistrationKey_IsTheSameHoweverItIsWritten(string number, string council) =>
        Assert.Equal("WESTBENGALMEDICALCOUNCIL:WB12345", MedicalRegistration.Of(number, council)!.Key);

    [Fact]
    public void RegistrationKey_KeepsDifferentDoctorsApart()
    {
        string[] keys =
        [
            Key("2010/1/123", "WBMC"),
            Key("2010/11/23", "WBMC"),
            Key("2010123", "WBMC"),
            Key("2010/1/123", "DMC"),
            Key("C2010/1/123", "WBM"),
        ];

        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.Equal(Key("2010/1/123", "WBMC"), Key("2010 - 1 - 123", "wbmc"));
    }

    [Fact]
    public void Registration_KeepsWhatWasTyped()
    {
        var registration = MedicalRegistration.Of(" wb 12345 ", " Dental Council ")!;

        Assert.Equal("wb 12345", registration.Number);
        Assert.Equal("Dental Council", registration.Council);
    }

    [Fact]
    public void Add_IsPendingWithAnAddressOfItsOwn()
    {
        var doctor = NewDoctor("Dr. Asha Sén");

        Assert.Equal(VerificationStatus.Pending, doctor.Status);
        Assert.Equal("dr-asha-sen-65f0c0ffee", doctor.Slug);
        Assert.Equal("doctor-65f0c0ffee", NewDoctor("ডাঃ আশা সেন").Slug);
        Assert.False(doctor.Profile.ContactPublic);
    }

    [Theory]
    [InlineData(VerificationStatus.Pending)]
    [InlineData(VerificationStatus.Verified)]
    [InlineData(VerificationStatus.Rejected)]
    [InlineData(VerificationStatus.Suspended)]
    public void Close_FromEveryStatus_AndComingBackNeedsANewDecision(VerificationStatus status)
    {
        var doctor = new Doctor(Id, "slug", Identity("Dr Sen"), Profile, status, "A reason", hidesUsed: 0);

        Assert.False(doctor.Reopen(Now));
        Assert.True(doctor.Close());
        Assert.False(doctor.Close());
        Assert.False(doctor.Change(Profile with { ExperienceYears = 6 }));
        Assert.Equal(5, doctor.Profile.ExperienceYears);
        Assert.True(doctor.Reopen(Now));
        Assert.Equal(VerificationStatus.Pending, doctor.Status);
        Assert.Equal("A reason", doctor.StatusReason);
    }

    [Theory]
    [InlineData(DoctorAction.Approve, VerificationStatus.Pending, VerificationStatus.Verified)]
    [InlineData(DoctorAction.Reject, VerificationStatus.Pending, VerificationStatus.Rejected)]
    [InlineData(DoctorAction.Suspend, VerificationStatus.Verified, VerificationStatus.Suspended)]
    [InlineData(DoctorAction.Restore, VerificationStatus.Suspended, VerificationStatus.Verified)]
    public void Decide_AllowsOnlyTheArrowsOfTheWorkflow(DoctorAction action, VerificationStatus from, VerificationStatus to)
    {
        var decision = new DoctorDecision(ClinicId, action, StaffId, DateTime.UnixEpoch);
        foreach (var status in Enum.GetValues<VerificationStatus>())
        {
            var doctor = WithStatus(status, "Old reason");

            Assert.Equal(status == from, doctor.Decide(decision, "New reason"));

            Assert.Equal(status == from ? to : status, doctor.Status);
            Assert.Equal(status == from ? decision : null, doctor.LastDecision);
            Assert.Equal(status != from ? "Old reason" : Doctor.NeedsReason(action) ? "New reason" : null, doctor.StatusReason);
        }
    }

    [Theory]
    [InlineData(DoctorAction.Reject)]
    [InlineData(DoctorAction.Suspend)]
    public void Decide_WithoutANeededReason_Throws(DoctorAction action) =>
        Assert.Throws<ArgumentException>(() => WithStatus(VerificationStatus.Pending, null)
            .Decide(new DoctorDecision(ClinicId, action, StaffId, DateTime.UnixEpoch), " "));

    [Theory]
    [InlineData(VerificationStatus.Pending, true, "A reason")]
    [InlineData(VerificationStatus.Verified, true, "A reason")]
    [InlineData(VerificationStatus.Rejected, true, null)]
    [InlineData(VerificationStatus.Suspended, false, "A reason")]
    [InlineData(VerificationStatus.Closed, false, "A reason")]
    public void Correct_ReturnsToPending_AndNeverEndsASuspension(VerificationStatus status, bool isAllowed, string? reason)
    {
        var doctor = WithStatus(status, "A reason");
        var other = MedicalRegistration.Of("999", "WBMC")!;

        Assert.Equal(isAllowed, doctor.Correct("Dr Roy", other, Now));

        Assert.Equal(isAllowed ? VerificationStatus.Pending : status, doctor.Status);
        Assert.Equal(isAllowed ? "999" : "12345", doctor.Identity.Registration.Number);
        Assert.Equal(isAllowed ? "dr-roy-65f0c0ffee" : "slug", doctor.Slug);
        Assert.Equal(reason, doctor.StatusReason);
    }

    [Fact]
    public void Correct_WithTheSameDetails_KeepsTheStatus()
    {
        var doctor = WithStatus(VerificationStatus.Verified, null);

        Assert.True(doctor.Correct("Dr Sen", MedicalRegistration.Of("12345", "WBMC")!, Now));

        Assert.Equal(VerificationStatus.Verified, doctor.Status);
    }

    [Theory]
    [InlineData(VerificationStatus.Pending, true)]
    [InlineData(VerificationStatus.Rejected, true)]
    [InlineData(VerificationStatus.Verified, false)]
    [InlineData(VerificationStatus.Suspended, false)]
    [InlineData(VerificationStatus.Closed, false)]
    public void ReceiveCertificate_OnlyWhileAnAdminWillLookAtIt(VerificationStatus status, bool isAllowed)
    {
        var doctor = WithStatus(status, null);

        Assert.Equal(isAllowed, doctor.ReceiveCertificate(Now));

        Assert.Equal(isAllowed ? VerificationStatus.Pending : status, doctor.Status);
    }

    [Fact]
    public void SubmittedAt_IsWhenTheLatestWaitStarted()
    {
        var doctor = NewDoctor("Dr Sen");
        doctor.ReceiveCertificate(Now.AddHours(1));
        doctor.Correct("Dr Roy", doctor.Identity.Registration, Now.AddHours(2));
        Assert.Equal(Now, doctor.SubmittedAt);

        doctor.Decide(new DoctorDecision(ClinicId, DoctorAction.Reject, StaffId, Now), "A reason");
        doctor.ReceiveCertificate(Now.AddHours(3));
        Assert.Equal(Now.AddHours(3), doctor.SubmittedAt);

        doctor.Decide(new DoctorDecision(ClinicId, DoctorAction.Approve, StaffId, Now), reason: null);
        doctor.Correct("Dr Sen", doctor.Identity.Registration, Now.AddHours(4));
        Assert.Equal(Now.AddHours(4), doctor.SubmittedAt);

        doctor.Close();
        doctor.Reopen(Now.AddHours(5));
        Assert.Equal(Now.AddHours(5), doctor.SubmittedAt);
    }

    [Fact]
    public void NumberKey_IsTheSameAtEveryCouncil() => Assert.Equal(
        MedicalRegistration.Of("2010 / 1", "WBMC")!.NumberKey, MedicalRegistration.Of("2010-1", "West Bengal: Medical Council")!.NumberKey);

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1 }, CertificateFile.Jpeg)]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1 }, CertificateFile.Png)]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, CertificateFile.Pdf)]
    [InlineData(new byte[] { 0x4D, 0x5A, 0x90, 0x00 }, null)]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, null)]
    [InlineData(new byte[0], null)]
    public void CertificateFile_IsRecognisedByItsContent(byte[] content, string? type) =>
        Assert.Equal(type, CertificateFile.TypeOf(content));

    [Theory]
    [InlineData(AffiliationStatus.Requested, true, true, false)]
    [InlineData(AffiliationStatus.Active, false, true, false)]
    [InlineData(AffiliationStatus.Ended, false, false, true)]
    public void Affiliation_AllowsOnlyTheArrowsOfTheWorkflow(AffiliationStatus from, bool accept, bool end, bool requestAgain)
    {
        AssertChange(from, link => link.Accept(), accept, AffiliationStatus.Active);
        AssertChange(from, link => link.End(), end, AffiliationStatus.Ended);
        AssertChange(from, link => link.RequestAgain(StaffId), requestAgain, AffiliationStatus.Requested);
    }

    private static void AssertChange(
        AffiliationStatus from, Func<Affiliation, bool> change, bool isAllowed, AffiliationStatus to)
    {
        var link = new Affiliation(Id, ClinicId, Id, from, StaffId);

        Assert.Equal(isAllowed, change(link));
        Assert.Equal(isAllowed ? to : from, link.Status);
    }

    private static string Key(string number, string council) => MedicalRegistration.Of(number, council)!.Key;

    private static Doctor WithStatus(VerificationStatus status, string? reason) =>
        new(Id, "slug", Identity("Dr Sen"), Profile, status, reason, hidesUsed: 0);

    private static Doctor NewDoctor(string name) => Doctor.Add(Id, Identity(name), Profile, Now);

    private static DoctorIdentity Identity(string name) =>
        new(name, "65f0c0ffee65f0c0ffee65ca", "MBBS", Specialisation: null, MedicalRegistration.Of("12345", "WBMC")!);
}
