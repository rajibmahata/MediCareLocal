using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.UnitTests.Clinics;

public sealed class ClinicTests
{
    private const string Id = "65f0c0ffee65f0c0ffee65c1";

    private static readonly DateTime Now = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);

    // One degree of latitude is 111.2 km.
    private static readonly Location Centre = Location.InIndia(22.58, 88.41)!;
    private static readonly Location Near = Location.InIndia(22.58 + (9.9 / 111.2), 88.41)!;
    private static readonly Location Far = Location.InIndia(22.58 + (10.1 / 111.2), 88.41)!;

    private static readonly ClinicProfile Profile = new()
    {
        Name = "Sen Clinic",
        Phone = "+916000000001",
        Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
        PinCode = "700091",
        Location = Near,
    };

    [Fact]
    public void Register_IsPending()
    {
        var clinic = Clinic.Register(Id, "sen@example.com", Profile, Centre, Now);

        Assert.Equal(ClinicStatus.Pending, clinic.Status);
        Assert.Equal(9.9, clinic.PinDistanceKm!.Value, 0.05);
        Assert.False(clinic.IsFarFromPinCentre);
    }

    [Fact]
    public void MapPin_MoreThan10KmFromTheCentre_IsFar()
    {
        Assert.True(Clinic.Register(Id, "sen@example.com", Profile with { Location = Far }, Centre, Now).IsFarFromPinCentre);
    }

    [Fact]
    public void MapPin_WhenTheCentreIsUnknown_HasNoDistance()
    {
        var clinic = Clinic.Register(Id, "sen@example.com", Profile, pinCentre: null, Now);

        Assert.Null(clinic.PinDistanceKm);
        Assert.False(clinic.IsFarFromPinCentre);
    }

    [Fact]
    public void Change_MeasuresTheDistanceAgain()
    {
        var clinic = Of(ClinicStatus.Rejected);

        Assert.True(clinic.Change(Profile with { Location = Far }, Centre));

        Assert.True(clinic.IsFarFromPinCentre);
    }

    [Theory]
    [InlineData(ClinicStatus.Active)]
    [InlineData(ClinicStatus.Suspended)]
    public void Change_OfTheMapPinAfterTheApproval_StaysNearThePinCode(ClinicStatus status)
    {
        var clinic = Of(status);

        Assert.False(clinic.Change(Profile with { Location = Far }, Centre));
        Assert.Equal(Near, clinic.Profile.Location);
        Assert.True(clinic.Change(Profile with { Location = Centre }, Centre));
    }

    [Fact]
    public void Change_OfTheRest_WorksForAClinicThatWasApprovedFarAway()
    {
        var clinic = new Clinic(Id, "sen-clinic", "sen@example.com", Profile with { Location = Far }, null, ClinicStatus.Active, null);

        Assert.True(clinic.Change(clinic.Profile with { ServiceRadiusKm = 8 }, Centre));
    }

    [Theory]
    [InlineData(ClinicStatus.Pending, true)]
    [InlineData(ClinicStatus.Rejected, true)]
    [InlineData(ClinicStatus.Active, false)]
    [InlineData(ClinicStatus.Suspended, false)]
    [InlineData(ClinicStatus.Closed, false)]
    public void Change_OfNameOrPinCode_IsOnlyAllowedBeforeTheApproval(ClinicStatus status, bool allowed)
    {
        Assert.Equal(allowed, Of(status).Change(Profile with { Name = "Roy Clinic" }, Centre));
        Assert.Equal(allowed, Of(status).Change(Profile with { PinCode = "700092" }, Centre));
    }

    [Theory]
    [InlineData(ClinicStatus.Active, true)]
    [InlineData(ClinicStatus.Suspended, true)]
    [InlineData(ClinicStatus.Closed, false)]
    public void Change_OfTheRest_IsAllowedUntilTheClinicCloses(ClinicStatus status, bool allowed)
    {
        var clinic = Of(status);

        Assert.Equal(allowed, clinic.Change(Profile with { ServiceRadiusKm = 8 }, Centre));

        Assert.Equal(allowed ? 8 : ClinicProfile.UsualServiceRadiusKm, clinic.Profile.ServiceRadiusKm);
        Assert.Equal(status, clinic.Status);
    }

    [Theory]
    [InlineData(ClinicStatus.Pending)]
    [InlineData(ClinicStatus.Active)]
    [InlineData(ClinicStatus.Suspended)]
    [InlineData(ClinicStatus.Closed)]
    public void Resubmit_OfAClinicThatIsNotRejected_ChangesNothing(ClinicStatus status)
    {
        var clinic = Of(status);

        Assert.False(clinic.Resubmit(Centre, Now));

        Assert.Equal(status, clinic.Status);
    }

    [Fact]
    public void Resubmit_OfARejectedClinic_IsPendingWithoutTheOldReason()
    {
        var clinic = Of(ClinicStatus.Rejected);

        Assert.True(clinic.Resubmit(Centre, Now));

        Assert.Equal(ClinicStatus.Pending, clinic.Status);
        Assert.Null(clinic.StatusReason);
    }

    [Theory]
    [InlineData(ClinicStatus.Pending)]
    [InlineData(ClinicStatus.Active)]
    [InlineData(ClinicStatus.Rejected)]
    [InlineData(ClinicStatus.Suspended)]
    public void CloseAndReopen_NeedsANewDecisionAndKeepsTheOldReason(ClinicStatus status)
    {
        var clinic = Of(status);

        Assert.False(clinic.Reopen(Now));
        Assert.True(clinic.Close());
        Assert.Equal(ClinicStatus.Closed, clinic.Status);
        Assert.False(clinic.Close());
        Assert.True(clinic.Reopen(Now));

        Assert.Equal(ClinicStatus.Pending, clinic.Status);
        Assert.Equal("An old reason", clinic.StatusReason);
    }

    [Fact]
    public void SubmittedAt_IsWhenTheLatestWaitStarted()
    {
        var clinic = Clinic.Register(Id, "sen@example.com", Profile, Centre, Now);
        Assert.Equal(Now, clinic.SubmittedAt);

        clinic.Change(Profile with { ServiceRadiusKm = 8 }, Centre);
        clinic.Decide(new ClinicDecision(Id, ClinicAction.Reject, Id, Now.AddHours(1)), "A reason");
        Assert.Equal(Now, clinic.SubmittedAt);

        clinic.Resubmit(Centre, Now.AddHours(2));
        Assert.Equal(Now.AddHours(2), clinic.SubmittedAt);
        clinic.Close();
        clinic.Reopen(Now.AddHours(3));
        Assert.Equal(Now.AddHours(3), clinic.SubmittedAt);
    }

    [Theory]
    [InlineData("Sen Clinic", "sen-clinic-65f0c0ffee")]
    [InlineData("  Dr. Séñ's  Clinic & Lab ", "dr-sen-s-clinic-lab-65f0c0ffee")]
    [InlineData("সেন ক্লিনিক", "clinic-65f0c0ffee")]
    public void Slug_IsReadableAndHasAPartOfTheId(string name, string slug)
    {
        Assert.Equal(slug, Clinic.Register(Id, "sen@example.com", Profile with { Name = name }, Centre, Now).Slug);
    }

    [Fact]
    public void Slug_FollowsTheNameAndIsNeverTooLong()
    {
        var clinic = Of(ClinicStatus.Pending);

        clinic.Change(Profile with { Name = new string('a', 120) }, Centre);

        Assert.Equal(new string('a', 60) + "-65f0c0ffee", clinic.Slug);
    }

    [Fact]
    public void Differences_NameTheFieldsAndNotTheValues()
    {
        var other = Profile with { Phone = "+916000000002", Languages = ["Bengali"], OpeningHours = [new OpeningHours(1, new(9, 0), new(13, 0))] };

        Assert.Equal(["phone", "openingHours", "languages"], Profile.DifferencesFrom(other));
        Assert.Empty(other.DifferencesFrom(other with { Languages = ["Bengali"] }));
    }

    [Fact]
    public void Decide_FollowsTheArrowsOfTheWorkflowAndNoOthers()
    {
        var arrows = new Dictionary<(ClinicStatus, ClinicAction), ClinicStatus>
        {
            [(ClinicStatus.Pending, ClinicAction.Approve)] = ClinicStatus.Active,
            [(ClinicStatus.Pending, ClinicAction.Reject)] = ClinicStatus.Rejected,
            [(ClinicStatus.Active, ClinicAction.Suspend)] = ClinicStatus.Suspended,
            [(ClinicStatus.Suspended, ClinicAction.Restore)] = ClinicStatus.Active,
        };
        foreach (var status in Enum.GetValues<ClinicStatus>())
        {
            foreach (var action in Enum.GetValues<ClinicAction>())
            {
                var clinic = Of(status);
                var isArrow = arrows.TryGetValue((status, action), out var next);

                Assert.Equal(isArrow, clinic.Decide(Decision(action), "A new reason"));

                Assert.Equal(isArrow ? next : status, clinic.Status);
                Assert.Equal(isArrow, clinic.LastDecision is not null);
                Assert.Equal(
                    !isArrow ? "An old reason" : Clinic.NeedsReason(action) ? "A new reason" : null, clinic.StatusReason);
            }
        }
    }

    [Theory]
    [InlineData(ClinicStatus.Pending, ClinicAction.Reject)]
    [InlineData(ClinicStatus.Active, ClinicAction.Suspend)]
    public void Decide_WithoutTheReasonThatItNeeds_Throws(ClinicStatus status, ClinicAction action)
    {
        var clinic = Of(status);

        Assert.Throws<ArgumentException>(() => clinic.Decide(Decision(action), " "));
        Assert.Equal(status, clinic.Status);
    }

    private static ClinicDecision Decision(ClinicAction action) =>
        new("65f0c0ffee65f0c0ffee65e1", action, "65f0c0ffee65f0c0ffee65f1", new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc));

    private static Clinic Of(ClinicStatus status) => new(Id, "sen-clinic", "sen@example.com", Profile, null, status, "An old reason");
}
