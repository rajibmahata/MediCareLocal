using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <summary>What the audit log calls the changes in the queue.</summary>
internal static class BookingAudit
{
    public static string ActionOf(BookingStatus status) => status switch
    {
        BookingStatus.Waiting => "BOOKING_WAITING",
        BookingStatus.InProgress => "BOOKING_IN_PROGRESS",
        BookingStatus.Done => "BOOKING_DONE",
        BookingStatus.NoShow => "BOOKING_NO_SHOW",
        BookingStatus.Cancelled => "BOOKING_CANCELLED",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "The queue never sets this status."),
    };
}
