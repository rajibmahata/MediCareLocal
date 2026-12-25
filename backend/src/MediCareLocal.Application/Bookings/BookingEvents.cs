using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <summary>The events of <c>docs/NOTIFICATIONS.md</c> about one booking.</summary>
internal static class BookingEvents
{
    /// <summary>Well after the 10 seconds in which the front desk can take a tap back.</summary>
    private static readonly TimeSpan ReviewRequestDelay = TimeSpan.FromMinutes(1);

    public const string ConfirmedEvent = "BOOKING_CONFIRMED";
    public const string CancelledEvent = "BOOKING_CANCELLED";
    public const string ReviewRequestEvent = "REVIEW_REQUEST";
    public const string BookingId = "bookingId";

    public static OutboxEvent Confirmed(string bookingId) => new(ConfirmedEvent, (BookingId, bookingId));

    public static OutboxEvent Cancelled(string bookingId) => new(CancelledEvent, (BookingId, bookingId));

    /// <summary>
    /// The review link, for a booking that has just become DONE. It waits until the tap can no longer be taken back,
    /// and until the morning when it is night.
    /// </summary>
    public static OutboxEvent ReviewRequest(Booking done) => new(ReviewRequestEvent, (BookingId, done.Id))
    {
        NotBefore = NotificationRules.NextAllowed(done.DoneAt!.Value + ReviewRequestDelay),
    };
}
