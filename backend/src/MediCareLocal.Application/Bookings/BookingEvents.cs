using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Bookings;

/// <summary>The events of <c>docs/NOTIFICATIONS.md</c> about bookings.</summary>
internal static class BookingEvents
{
    public const string ConfirmedEvent = "BOOKING_CONFIRMED";
    public const string CancelledEvent = "BOOKING_CANCELLED";
    public const string ScheduleChangedEvent = "SCHEDULE_CHANGED";
    public const string BookingId = "bookingId";
    public const string ChangeId = "changeId";

    public static OutboxEvent Confirmed(string bookingId) => new(ConfirmedEvent, (BookingId, bookingId));

    public static OutboxEvent Cancelled(string bookingId) => new(CancelledEvent, (BookingId, bookingId));

    /// <summary>For the patient of one booking that needs a new time.</summary>
    public static OutboxEvent ScheduleChanged(string bookingId) => new(ScheduleChangedEvent, (BookingId, bookingId));

    /// <summary>One summary of the whole change, for the doctor, the clinic and the admins.</summary>
    public static OutboxEvent ScheduleChangeSummary(string changeId) => new(ScheduleChangedEvent, (ChangeId, changeId));
}
