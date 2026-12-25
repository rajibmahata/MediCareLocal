using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.UnitTests.Bookings;

public sealed class BookingTests
{
    private static readonly DateTime Now = new(2027, 1, 30, 10, 0, 0, DateTimeKind.Utc);

    /// <summary>Midnight in India at the start of the date of the visit.</summary>
    private static readonly DateTime DayStart = new(2027, 1, 30, 18, 30, 0, DateTimeKind.Utc);

    private static readonly DateTime Visit = Now.AddDays(1);

    private static readonly BookedSlot Slot = new("slot", "session", "clinic", "doctor", new DateOnly(2027, 1, 31), Now.AddDays(1));

    [Theory]
    [InlineData(BookingStatus.Confirmed, true)]
    [InlineData(BookingStatus.Waiting, false)]
    [InlineData(BookingStatus.InProgress, false)]
    [InlineData(BookingStatus.Done, false)]
    [InlineData(BookingStatus.NoShow, false)]
    [InlineData(BookingStatus.Cancelled, false)]
    [InlineData(BookingStatus.NeedsReschedule, false)]
    [InlineData(BookingStatus.Rescheduled, false)]
    public void AskForNewTime_FollowsTheArrowsOfTheWorkflow(BookingStatus status, bool allowed)
    {
        var booking = With(status);

        Assert.Equal(allowed, booking.AskForNewTime(Now));

        Assert.Equal(allowed ? BookingStatus.NeedsReschedule : status, booking.Status);
        Assert.Equal(allowed ? 2 : 1, booking.History.Count);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, -1, false)]
    [InlineData(BookingStatus.Confirmed, 0, true)]
    [InlineData(BookingStatus.NeedsReschedule, 0, false)]
    [InlineData(BookingStatus.NeedsReschedule, 60, false)]
    public void PatientCanChange_UntilTheVisitStarts_OrLongerWhenTheSessionWasCancelled(BookingStatus status, int minutesAfterStart, bool tooLate) =>
        Assert.Equal(tooLate, With(status).IsTooLateForPatient(Visit.AddMinutes(minutesAfterStart)));

    [Theory]
    [InlineData(BookingStatus.Confirmed, true)]
    [InlineData(BookingStatus.Waiting, true)]
    [InlineData(BookingStatus.NeedsReschedule, true)]
    [InlineData(BookingStatus.InProgress, false)]
    [InlineData(BookingStatus.Done, false)]
    [InlineData(BookingStatus.NoShow, false)]
    [InlineData(BookingStatus.Cancelled, false)]
    [InlineData(BookingStatus.Rescheduled, false)]
    public void Cancel_FollowsTheArrowsOfTheWorkflow(BookingStatus status, bool allowed)
    {
        var booking = With(status);

        Assert.Equal(allowed, booking.Cancel(Now));

        Assert.Equal(allowed ? BookingStatus.Cancelled : status, booking.Status);
        Assert.Equal(allowed ? 2 : 1, booking.History.Count);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, true)]
    [InlineData(BookingStatus.NeedsReschedule, true)]
    [InlineData(BookingStatus.Waiting, false)]
    [InlineData(BookingStatus.InProgress, false)]
    [InlineData(BookingStatus.Done, false)]
    [InlineData(BookingStatus.NoShow, false)]
    [InlineData(BookingStatus.Cancelled, false)]
    [InlineData(BookingStatus.Rescheduled, false)]
    public void Reschedule_FollowsTheArrowsOfTheWorkflow(BookingStatus status, bool allowed)
    {
        var booking = With(status);

        Assert.Equal(allowed, booking.Reschedule(Now));

        Assert.Equal(allowed ? BookingStatus.Rescheduled : status, booking.Status);
        Assert.Equal(allowed ? 2 : 1, booking.History.Count);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, true)]
    [InlineData(BookingStatus.Waiting, true)]
    [InlineData(BookingStatus.InProgress, true)]
    [InlineData(BookingStatus.Done, true)]
    [InlineData(BookingStatus.NoShow, false)]
    [InlineData(BookingStatus.Cancelled, false)]
    [InlineData(BookingStatus.NeedsReschedule, false)]
    [InlineData(BookingStatus.Rescheduled, false)]
    public void KeepsSlot_IsTheListOfTheDataModel(BookingStatus status, bool keeps) => Assert.Equal(keeps, With(status).KeepsSlot);

    [Fact]
    public void Cancel_KeepsTheSerialNumber()
    {
        var booking = Booking.Confirm("id", "patient", Slot, 7, BookingFor.Family, "key", Now);

        booking.Cancel(Now.AddHours(1));

        Assert.Equal(7, booking.SerialNumber);
        Assert.Equal([new(BookingStatus.Confirmed, Now), new StatusChange(BookingStatus.Cancelled, Now.AddHours(1))], booking.History);
    }

    /// <summary>QA-BOOK-05: all 64 pairs, on the day of the visit and after its start.</summary>
    [Fact]
    public void MoveInQueue_FollowsOnlyTheArrowsOfTheWorkflow()
    {
        (BookingStatus, BookingStatus)[] arrows =
        [
            (BookingStatus.Confirmed, BookingStatus.Waiting),
            (BookingStatus.Confirmed, BookingStatus.NoShow),
            (BookingStatus.Waiting, BookingStatus.InProgress),
            (BookingStatus.Waiting, BookingStatus.NoShow),
            (BookingStatus.InProgress, BookingStatus.Done),
            (BookingStatus.NoShow, BookingStatus.Done),
        ];

        foreach (var from in Enum.GetValues<BookingStatus>())
        {
            foreach (var to in Enum.GetValues<BookingStatus>())
            {
                var booking = With(from);
                var allowed = arrows.Contains((from, to));

                Assert.True(allowed == booking.MoveInQueue(to, Visit), $"{from} to {to}");

                Assert.Equal(allowed ? to : from, booking.Status);
                Assert.Equal(from, booking.LoadedStatus);
                Assert.Equal(allowed ? 2 : 1, booking.History.Count);
            }
        }
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatus.Waiting)]
    [InlineData(BookingStatus.Waiting, BookingStatus.InProgress)]
    [InlineData(BookingStatus.InProgress, BookingStatus.Done)]
    public void MoveInQueue_WorksOnlyOnTheDateInIndia(BookingStatus from, BookingStatus to)
    {
        Assert.False(With(from).MoveInQueue(to, DayStart.AddSeconds(-1)));
        Assert.True(With(from).MoveInQueue(to, DayStart));
        Assert.True(With(from).MoveInQueue(to, DayStart.AddDays(1).AddSeconds(-1)));
        Assert.False(With(from).MoveInQueue(to, DayStart.AddDays(1)));
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed)]
    [InlineData(BookingStatus.Waiting)]
    public void MoveInQueue_ToNoShow_NeedsAVisitThatShouldHaveStarted(BookingStatus from)
    {
        Assert.False(With(from).MoveInQueue(BookingStatus.NoShow, Visit.AddSeconds(-1)));
        Assert.True(With(from).MoveInQueue(BookingStatus.NoShow, Visit));
    }

    [Fact]
    public void MoveInQueue_CorrectsANoShowUntilTheEndOfTheNextDay()
    {
        Assert.True(With(BookingStatus.NoShow).MoveInQueue(BookingStatus.Done, DayStart.AddDays(2).AddSeconds(-1)));
        Assert.False(With(BookingStatus.NoShow).MoveInQueue(BookingStatus.Done, DayStart.AddDays(2)));
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatus.Waiting)]
    [InlineData(BookingStatus.Confirmed, BookingStatus.NoShow)]
    [InlineData(BookingStatus.Waiting, BookingStatus.InProgress)]
    [InlineData(BookingStatus.Waiting, BookingStatus.NoShow)]
    [InlineData(BookingStatus.InProgress, BookingStatus.Done)]
    [InlineData(BookingStatus.NoShow, BookingStatus.Done)]
    public void UndoInQueue_TakesTheChangeBackForTenSeconds(BookingStatus from, BookingStatus to)
    {
        var (inTime, late) = (Moved(from, to), Moved(from, to));

        Assert.True(inTime.UndoInQueue(to, Visit.AddSeconds(10)));
        Assert.False(late.UndoInQueue(to, Visit.AddSeconds(10).AddMilliseconds(1)));

        Assert.Equal([new StatusChange(from, Now)], inTime.History);
        Assert.Equal(to, inTime.LoadedStatus);
        Assert.Equal(to, late.Status);
    }

    [Fact]
    public void UndoInQueue_OfAnotherChange_IsRefused()
    {
        var booking = Moved(BookingStatus.Waiting, BookingStatus.InProgress);

        Assert.False(booking.UndoInQueue(BookingStatus.Waiting, Visit));
        Assert.True(booking.UndoInQueue(BookingStatus.InProgress, Visit));

        // The same request again, such as after a lost answer.
        Assert.False(booking.UndoInQueue(BookingStatus.InProgress, Visit));
        Assert.Equal(BookingStatus.Waiting, booking.Status);
    }

    [Fact]
    public void UndoInQueue_OfACancellation_IsRefused()
    {
        var booking = With(BookingStatus.Confirmed);
        booking.Cancel(Visit);

        Assert.False(booking.UndoInQueue(BookingStatus.Cancelled, Visit));
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatus.NoShow)]
    [InlineData(BookingStatus.InProgress, BookingStatus.Done)]
    public void UndoInQueue_NeverOpensABookingAfterItsDay(BookingStatus from, BookingStatus to)
    {
        var closed = With(from);
        Assert.True(closed.CloseAtDayEnd(DayStart.AddDays(1)));

        Assert.False(closed.UndoInQueue(to, DayStart.AddDays(1)));

        Assert.Equal(to, closed.Status);
    }

    [Fact]
    public void UndoInQueue_OfACorrectionOnTheNextDay_IsANoShowAgain()
    {
        var booking = With(BookingStatus.NoShow);
        booking.MoveInQueue(BookingStatus.Done, DayStart.AddDays(1));

        Assert.True(booking.UndoInQueue(BookingStatus.Done, DayStart.AddDays(1).AddSeconds(5)));

        Assert.Equal(BookingStatus.NoShow, booking.Status);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatus.NoShow)]
    [InlineData(BookingStatus.Waiting, BookingStatus.NoShow)]
    [InlineData(BookingStatus.InProgress, BookingStatus.Done)]
    [InlineData(BookingStatus.NeedsReschedule, BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Done, null)]
    [InlineData(BookingStatus.NoShow, null)]
    [InlineData(BookingStatus.Cancelled, null)]
    [InlineData(BookingStatus.Rescheduled, null)]
    public void CloseAtDayEnd_ClosesWhatIsOpen_AfterTheDateInIndia(BookingStatus status, BookingStatus? end)
    {
        var booking = With(status);

        Assert.False(booking.CloseAtDayEnd(DayStart.AddDays(1).AddSeconds(-1)));
        Assert.Equal(end is not null, booking.CloseAtDayEnd(DayStart.AddDays(1)));

        Assert.Equal(end ?? status, booking.Status);
        Assert.False(booking.CloseAtDayEnd(DayStart.AddDays(1)));
    }

    private static Booking Moved(BookingStatus from, BookingStatus to)
    {
        var booking = With(from);
        Assert.True(booking.MoveInQueue(to, Visit));

        // As it is loaded for the next request.
        return new("id", "patient", Slot, 7, BookingFor.Self, "key", booking.History);
    }

    private static Booking With(BookingStatus status) =>
        new("id", "patient", Slot, 7, BookingFor.Self, "key", [new StatusChange(status, Now)]);
}
