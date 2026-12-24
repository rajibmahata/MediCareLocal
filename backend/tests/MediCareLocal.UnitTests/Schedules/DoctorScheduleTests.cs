using MediCareLocal.Domain;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.UnitTests.Schedules;

public sealed class DoctorScheduleTests
{
    // A Thursday, 15:30 in India.
    private static readonly DateTime Now = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 24);
    private static readonly ScheduleLink First = new("link1", "clinic1", "doctor");
    private static readonly ScheduleLink Second = new("link2", "clinic2", "doctor");

    [Theory]
    [InlineData(29, 24)]
    [InlineData(31, 25)]
    public void DateInIndia_ChangesAtHalfPastSixUtc(int minute, int day) =>
        Assert.Equal(new DateOnly(2026, 12, day), IndiaTime.DateOf(new DateTime(2026, 12, 24, 18, minute, 0, DateTimeKind.Utc)));

    [Fact]
    public void TimeInIndia_IsStoredAsUtc() =>
        Assert.Equal(new DateTime(2026, 12, 23, 23, 30, 0, DateTimeKind.Utc), IndiaTime.ToUtc(Today, new TimeOnly(5, 0)));

    [Theory]
    [InlineData("18:00", "21:00", 15, 12)]
    [InlineData("18:00", "21:00", 25, 7)]
    [InlineData("18:00", "18:15", 15, 1)]
    public void Slots_FillTheSessionAndNeverGoPastItsEnd(string start, string end, int minutes, int expected)
    {
        var session = OneTime(First, Today, start, end, minutes);

        var slots = session.SlotTimes().ToList();

        Assert.Equal(expected, slots.Count);
        Assert.Equal(session.StartAt, slots[0].StartAt);
        Assert.True(slots[^1].EndAt <= session.EndAt);
        Assert.All(slots.Zip(slots.Skip(1)), pair => Assert.Equal(pair.First.EndAt, pair.Second.StartAt));
    }

    [Theory]
    [InlineData(4, "18:00", "21:00", true)]
    [InlineData(4, "20:59", "22:00", true)]
    [InlineData(4, "21:00", "22:00", false)]
    [InlineData(4, "17:00", "18:00", false)]
    [InlineData(5, "18:00", "21:00", false)]
    public void Templates_OverlapOnlyOnTheSameWeekdayAndTime(int weekday, string start, string end, bool expected)
    {
        var template = Weekly(4, "18:00", "21:00");
        var other = Weekly(weekday, start, end);

        Assert.Equal(expected, template.Overlaps(other));
        Assert.Equal(expected, other.Overlaps(template));
    }

    [Theory]
    [InlineData("2026-12-31", "2027-01-01", false)]
    [InlineData("2026-12-31", "2026-12-31", true)]
    [InlineData("2026-12-30", "2026-12-25", false)]
    public void Templates_OverlapOnlyWhenBothAreValidOnThatWeekday(string firstEnds, string secondStarts, bool expected)
    {
        // Thursdays. The third case shares some days, but no Thursday.
        var first = Weekly(4, "18:00", "21:00") with { ValidTo = Date(firstEnds) };
        var second = Weekly(4, "18:00", "21:00") with { ValidFrom = Date(secondStarts) };

        Assert.Equal(expected, first.Overlaps(second));
        Assert.Equal(expected, second.Overlaps(first));
    }

    [Fact]
    public void ToCreate_CoversTodayAndThirtyDays()
    {
        var everyDay = Enumerable.Range(1, 7).Select(day => Weekly(day, "18:00", "21:00"));

        var sessions = Plan([Pattern(First, [.. everyDay])]).ToCreate(First);

        Assert.Equal(Enumerable.Range(0, 31).Select(Today.AddDays), sessions.Select(session => session.ServiceDate));
        Assert.All(sessions, session => Assert.True(session is { FromPattern: true, SlotMinutes: 15, Mode: SessionMode.Slot }));
    }

    [Fact]
    public void ToCreate_LeavesOutWhatHasStartedAndDaysOffAndOtherDates()
    {
        // 15:00 has passed. Thursdays: 24 and 31 December, 7, 14 and 21 January.
        var schedule = Plan([new WeeklyPattern(
            First,
            [Weekly(4, "15:00", "17:00") with { ValidTo = Date("2027-01-14") }],
            new HashSet<DateOnly> { Date("2027-01-07") })]);

        Assert.Equal([Date("2026-12-31"), Date("2027-01-14")], schedule.ToCreate(First).Select(session => session.ServiceDate));
    }

    [Fact]
    public void ToCreate_LeavesOutWhatIsThereOrWasCancelledByHand()
    {
        var pattern = Pattern(First, Weekly(4, "18:00", "21:00"));
        var created = Plan([pattern]).ToCreate(First);
        var schedule = Plan([pattern], [.. created]);

        Assert.Empty(schedule.ToCreate(First));
        Assert.Empty(schedule.Without([created[1]], CancelReason.ByHand).ToCreate(First));
        Assert.Equal(created[1].StartAt, Assert.Single(schedule.Without([created[1]], CancelReason.DayOff).ToCreate(First)).StartAt);
    }

    [Fact]
    public void ToCreate_LeavesOutASessionThatOverlapsAnOpenOne()
    {
        var elsewhere = OneTime(Second, Today, "20:00", "22:00");
        var schedule = Plan([Pattern(First, Weekly(4, "18:00", "21:00"))], elsewhere);

        Assert.DoesNotContain(schedule.ToCreate(First), session => session.ServiceDate == Today);
        Assert.Equal(4, schedule.ToCreate(First).Count);
    }

    [Fact]
    public void Outdated_HasOnlySessionsThatThePatternNoLongerHas()
    {
        var kept = Plan([Pattern(First, Weekly(4, "18:00", "21:00"), Weekly(5, "18:00", "21:00"))]).ToCreate(First);
        var schedule = Plan(
            [Pattern(First, Weekly(4, "18:00", "21:00"))], [.. kept, OneTime(First, Today.AddDays(2), "10:00", "11:00")]);

        var outdated = schedule.Outdated(First);

        Assert.NotEmpty(outdated);
        Assert.All(outdated, session => Assert.Equal(DayOfWeek.Friday, session.ServiceDate.DayOfWeek));
        Assert.Equal(kept.Count(session => session.ServiceDate.DayOfWeek == DayOfWeek.Friday), outdated.Count);
    }

    [Fact]
    public void Outdated_WhenTheLengthOfAVisitChanges_HasTheSession()
    {
        var created = Plan([Pattern(First, Weekly(4, "18:00", "21:00"))]).ToCreate(First);
        var schedule = Plan([Pattern(First, Weekly(4, "18:00", "21:00") with { SlotMinutes = 20 })], [.. created]);

        Assert.Equal(created, schedule.Outdated(First));
    }

    [Fact]
    public void Conflicts_WithAnotherClinicOrItself()
    {
        var schedule = Plan([Pattern(Second, Weekly(4, "18:00", "21:00"))]);

        Assert.True(schedule.Conflicts(Pattern(First, Weekly(4, "20:00", "22:00"))));
        Assert.True(schedule.Conflicts(Pattern(First, Weekly(1, "10:00", "12:00"), Weekly(1, "11:00", "13:00"))));
        Assert.False(schedule.Conflicts(Pattern(First, Weekly(4, "21:00", "22:00"), Weekly(1, "10:00", "12:00"))));
        Assert.False(schedule.Conflicts(Pattern(Second, Weekly(4, "20:00", "22:00"))));
    }

    [Fact]
    public void Conflicts_WithASessionOfOneDate_AlsoFarAheadAndAtTheSameClinic()
    {
        var far = Date("2027-06-03");
        var pattern = Pattern(First, Weekly(4, "18:00", "21:00"));

        Assert.True(Plan([], OneTime(Second, far, "20:00", "22:00")).Conflicts(pattern));
        Assert.True(Plan([], OneTime(First, far, "18:00", "19:00")).Conflicts(pattern));
        Assert.False(Plan([], OneTime(Second, far, "21:00", "22:00")).Conflicts(pattern));
        Assert.False(Plan([], OneTime(Second, far, "20:00", "22:00"))
            .Conflicts(pattern with { DaysOff = new HashSet<DateOnly> { far } }));
    }

    [Fact]
    public void Conflicts_WithTheSessionThatIsGoingOnNow_AreIgnored()
    {
        var running = OneTime(Second, Today, "15:00", "17:00");

        var schedule = Plan([], running);

        Assert.False(schedule.Conflicts(Pattern(First, Weekly(4, "16:00", "18:00"))));
        Assert.DoesNotContain(
            schedule.With(Pattern(First, Weekly(4, "16:00", "18:00"))).ToCreate(First), session => session.ServiceDate == Today);
    }

    [Fact]
    public void Busy_WhenAPatternWillHaveASessionThatIsNotCreatedYet()
    {
        var far = Date("2027-06-03");
        var schedule = Plan([Pattern(Second, Weekly(4, "18:00", "21:00"))]);

        Assert.True(schedule.IsBusyDuring(OneTime(First, far, "20:00", "22:00")));
        Assert.False(schedule.IsBusyDuring(OneTime(First, far.AddDays(1), "20:00", "22:00")));
        Assert.False(schedule
            .With(Pattern(Second, Weekly(4, "18:00", "21:00")) with { DaysOff = new HashSet<DateOnly> { far } })
            .IsBusyDuring(OneTime(First, far, "20:00", "22:00")));
    }

    private static DoctorSchedule Plan(WeeklyPattern[] patterns, params VisitSession[] sessions) => new(patterns, sessions, Now);

    private static WeeklyPattern Pattern(ScheduleLink link, params WeeklyTemplate[] templates) => new(link, templates, new HashSet<DateOnly>());

    private static WeeklyTemplate Weekly(int weekday, string start, string end) =>
        new(weekday, Time(start), Time(end), 15, new DateOnly(2026, 1, 1), null);

    private static VisitSession OneTime(ScheduleLink link, DateOnly date, string start, string end, int minutes = 15) =>
        new(EntityId.New(), link, date, IndiaTime.ToUtc(date, Time(start)), IndiaTime.ToUtc(date, Time(end)), minutes, FromPattern: false);

    private static DateOnly Date(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", null);

    private static TimeOnly Time(string text) => TimeOnly.ParseExact(text, "HH:mm", null);
}
