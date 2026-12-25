using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Reviews;

internal static class ReviewEvents
{
    public const string PostedEvent = "REVIEW_POSTED";

    /// <summary>A booking has one review, so its id is enough.</summary>
    public static OutboxEvent Posted(string bookingId) => new(PostedEvent, (BookingEvents.BookingId, bookingId));
}
