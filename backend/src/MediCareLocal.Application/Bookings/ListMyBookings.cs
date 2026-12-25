using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Bookings;

/// <param name="Items">The latest visit first.</param>
/// <param name="NextCursor">To ask for the next page. Empty on the last page.</param>
public sealed record BookingPage(IReadOnlyList<BookingView> Items, string? NextCursor);

/// <summary>
/// The bookings of the patient who calls, also past and cancelled ones. The cursor is the id of the last booking of
/// a page. It never holds the time of a visit, because addresses are in the logs of the web server.
/// </summary>
public sealed class ListMyBookingsHandler(IBookingRepository bookings)
{
    private static readonly Error BadCursor = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["cursor"] = "Use the nextCursor of the page before." },
    };

    public async Task<Result<BookingPage>> HandleAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        BookingView? last = null;
        if (!string.IsNullOrEmpty(cursor))
        {
            last = await bookings.ReadAsync(cursor, cancellationToken);
            if (last is null)
            {
                return BadCursor;
            }
        }

        // One more than asked for tells if there is a next page.
        var found = await bookings.ReadPageAsync(last?.Booking, limit + 1, cancellationToken);
        return found.Count <= limit
            ? new BookingPage(found, NextCursor: null)
            : new BookingPage([.. found.Take(limit)], found[limit - 1].Booking.Id);
    }
}
