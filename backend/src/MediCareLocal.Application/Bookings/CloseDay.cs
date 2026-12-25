using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// Closes the bookings that are still open after their date in India (FR-BKG-10). The only message is the review
/// link for a visit that is done, because the time of the others is over. Safe to run twice, and on two workers at once.
/// </summary>
public sealed class CloseDayHandler(IUnitOfWork unitOfWork, IQueueRepository queue, IBookingRepository bookings, TimeProvider time)
{
    public const int MostAtOnce = 100;

    /// <returns>How many bookings were closed.</returns>
    public async Task<int> HandleAsync(CancellationToken cancellationToken)
    {
        var total = 0;
        int closed;
        do
        {
            closed = (await unitOfWork.RunAsync(CloseAsync, cancellationToken)).Value;
            total += closed;
        }
        while (closed == MostAtOnce);

        return total;
    }

    private async Task<Result<int>> CloseAsync(ITransaction transaction, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var open = await queue.FindLeftOpenAsync(IndiaTime.DateOf(now), MostAtOnce, cancellationToken);
        foreach (var booking in open)
        {
            // All reads of a transaction see one moment, and a change since then makes it run again.
            if (!booking.CloseAtDayEnd(now) || !await bookings.SaveStatusAsync(booking, cancellationToken))
            {
                throw new InvalidOperationException("An open booking of an earlier date could not be closed.");
            }

            transaction.Audit(new AuditEntry(BookingAudit.ActionOf(booking.Status), "booking", booking.Id, "status"));
            if (booking.DoneAt is not null)
            {
                transaction.Publish(BookingEvents.ReviewRequest(booking));
            }
        }

        return open.Count;
    }
}
