using MediCareLocal.Application.Access;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// Cancels a booking for its patient or its clinic, and frees the time. The patient can do it until the visit
/// starts, or until the day end when the doctor changed the session. The clinic can also cancel later, for a patient
/// who leaves before being called in.
/// </summary>
public sealed class CancelBookingHandler(
    IUnitOfWork unitOfWork, IBookingRepository bookings, BookingCancellation cancellation, ICaller caller, TimeProvider time)
{
    public async Task<Result<BookingView>> HandleAsync(string bookingId, CancellationToken cancellationToken)
    {
        var cancelled = await unitOfWork.RunAsync(
            (transaction, cancel) => CancelAsync(transaction, bookingId, cancel), cancellationToken);
        return cancelled.IsSuccess
            ? (await bookings.ReadAsync(bookingId, cancellationToken))!
            : cancelled.Error;
    }

    private async Task<Result> CancelAsync(ITransaction transaction, string bookingId, CancellationToken cancellationToken)
    {
        if (await bookings.FindAsync(bookingId, cancellationToken) is not { } booking)
        {
            return BookingErrors.NotFound;
        }

        // The answer of the first request may have been lost.
        if (booking.Status == BookingStatus.Cancelled)
        {
            return Result.Success();
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (caller.Tenant.Type == TenantType.Patient && booking.IsTooLateForPatient(now))
        {
            return BookingErrors.Started;
        }

        return await cancellation.CancelAsync(transaction, booking, now, cancellationToken)
            ? Result.Success()
            : BookingErrors.WrongStatus;
    }
}
