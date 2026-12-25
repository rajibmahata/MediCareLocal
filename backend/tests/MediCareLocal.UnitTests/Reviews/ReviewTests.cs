using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Reviews;

namespace MediCareLocal.UnitTests.Reviews;

public sealed class ReviewTests
{
    private static readonly DateTime Now = new(2027, 1, 30, 10, 0, 0, DateTimeKind.Utc);
    private static readonly BookedSlot Slot = new("slot", "session", "clinic", "doctor", new DateOnly(2027, 1, 30), Now);

    [Theory]
    [InlineData("Meena Das", "Meena D.")]
    [InlineData("  Meena   Rani  Das ", "Meena D.")]
    [InlineData("Meena", "Meena")]
    [InlineData("मीना दास", "मीना दा.")]
    [InlineData("মীনা দাস", "মীনা দা.")]
    [InlineData("Meena +916000000002", "Meena")]
    [InlineData("Meena meena@example.com", "Meena")]
    [InlineData("S.Kumar", "S K.")]
    [InlineData("Meena.Das", "Meena D.")]
    [InlineData("Meena_Das,", "Meena D.")]
    [InlineData("Meena-Das", "Meena D.")]
    [InlineData("Meena/Das", "Meena D.")]
    [InlineData("Meena\u2009Das", "Meena D.")]
    [InlineData("Meena D'Souza", "Meena D.")]
    [InlineData("Das, Meena", null)]
    [InlineData("...", null)]
    [InlineData("Dr. Meena Das", "Dr D.")]
    [InlineData("+916000000002 Das", null)]
    [InlineData("+916000000002", null)]
    [InlineData("meena@example.com", null)]
    public void PublicName_IsTheFirstNameAndTheLastInitial(string name, string? shown) =>
        Assert.Equal(shown, ReviewAuthor.DisplayNameOf(name));

    [Fact]
    public void ReviewTime_IsThirtyDaysFromTheMomentTheVisitWasDone()
    {
        var booking = With(BookingStatus.Done);

        // For 10 seconds the front desk can take the tap back, and saving that takes a moment.
        Assert.False(booking.IsInReviewTime(Now.AddSeconds(20)));
        Assert.True(booking.IsInReviewTime(Now.AddSeconds(21)));
        Assert.True(booking.IsInReviewTime(Now.AddDays(30)));
        Assert.False(booking.IsInReviewTime(Now.AddDays(30).AddMilliseconds(1)));
    }

    [Fact]
    public void ReviewTime_IsOnlyForAVisitThatIsDone() =>
        Assert.Equal([BookingStatus.Done], Enum.GetValues<BookingStatus>().Where(status => With(status).IsInReviewTime(Now.AddMinutes(1))));

    private static Booking With(BookingStatus status) =>
        new("id", "patient", Slot, 1, BookingFor.Self, "key", [new StatusChange(status, Now)]);
}
