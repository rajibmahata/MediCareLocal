using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.UnitTests.Bookings;

public sealed class BookingTests
{
    private static readonly DateTime Now = new(2027, 1, 30, 10, 0, 0, DateTimeKind.Utc);

    private static readonly BookedSlot Slot = new("slot", "session", "clinic", "doctor", new DateOnly(2027, 1, 31), Now.AddDays(1));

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

    private static Booking With(BookingStatus status) =>
        new("id", "patient", Slot, 7, BookingFor.Self, "key", [new StatusChange(status, Now)]);
}
