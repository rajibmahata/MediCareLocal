using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.UnitTests.Doctors;

public sealed class DoctorTests
{
    private const string Id = "65f0c0ffee65f0c0ffee65d1";
    private const string ClinicId = "65f0c0ffee65f0c0ffee65c1";
    private const string StaffId = "65f0c0ffee65f0c0ffee65a1";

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

        Assert.False(doctor.Reopen());
        Assert.True(doctor.Close());
        Assert.False(doctor.Close());
        Assert.False(doctor.Change(Profile with { ExperienceYears = 6 }));
        Assert.Equal(5, doctor.Profile.ExperienceYears);
        Assert.True(doctor.Reopen());
        Assert.Equal(VerificationStatus.Pending, doctor.Status);
        Assert.Equal("A reason", doctor.StatusReason);
    }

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

    private static Doctor NewDoctor(string name) => Doctor.Add(Id, Identity(name), Profile);

    private static DoctorIdentity Identity(string name) =>
        new(name, "65f0c0ffee65f0c0ffee65ca", "MBBS", Specialisation: null, MedicalRegistration.Of("12345", "WBMC")!);
}
