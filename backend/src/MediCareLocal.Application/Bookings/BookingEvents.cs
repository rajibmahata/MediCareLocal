using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Bookings;

/// <summary>The events of <c>docs/NOTIFICATIONS.md</c> about one booking.</summary>
internal static class BookingEvents
{
    public const string ConfirmedEvent = "BOOKING_CONFIRMED";
    public const string CancelledEvent = "BOOKING_CANCELLED";
    public const string BookingId = "bookingId";

    public static OutboxEvent Confirmed(string bookingId) => new(ConfirmedEvent, (BookingId, bookingId));

    public static OutboxEvent Cancelled(string bookingId) => new(CancelledEvent, (BookingId, bookingId));
}
