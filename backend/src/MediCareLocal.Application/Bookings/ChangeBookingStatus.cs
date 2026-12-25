using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <param name="BookingId">A booking of the clinic that calls.</param>
/// <param name="Status">The new status. To undo, the status that was set by mistake.</param>
/// <param name="Undo">Takes the change back instead.</param>
public sealed record ChangeBookingStatus(string BookingId, BookingStatus Status, bool Undo);

/// <summary>The front desk moves a patient through the day, and can take back a wrong tap for some seconds.</summary>
public sealed class ChangeBookingStatusHandler(
    IUnitOfWork unitOfWork, IQueueRepository queue, IBookingRepository bookings, TimeProvider time)
{
    private static readonly Error NotFound = new(ErrorCode.NotFound, "Not found.");
    private static readonly Error NotAllowed = new(ErrorCode.InvalidStateChange, "The booking cannot get this status now.");
    private static readonly Error TooLate = new(ErrorCode.InvalidStateChange, "This change can no longer be taken back.");

    public async Task<Result<QueueEntry>> HandleAsync(ChangeBookingStatus command, CancellationToken cancellationToken)
    {
        var changed = await unitOfWork.RunAsync(
            (transaction, cancel) => ChangeAsync(transaction, command, cancel), cancellationToken);
        return changed.IsSuccess
            ? (await queue.ReadEntryAsync(command.BookingId, cancellationToken))!
            : changed.Error;
    }

    private async Task<Result> ChangeAsync(ITransaction transaction, ChangeBookingStatus command, CancellationToken cancellationToken)
    {
        if (await queue.FindAsync(command.BookingId, cancellationToken) is not { } booking)
        {
            return NotFound;
        }

        var request = booking.DoneAt is null ? null : BookingEvents.ReviewRequest(booking);
        var now = time.GetUtcNow().UtcDateTime;
        if (!(command.Undo ? booking.UndoInQueue(command.Status, now) : booking.MoveInQueue(command.Status, now)))
        {
            return command.Undo ? TooLate : NotAllowed;
        }

        // The patients of a cancelled session have been asked for a new time. A no-show that is open again would miss that.
        if (command.Undo
            && booking.Status is BookingStatus.Confirmed or BookingStatus.Waiting
            && !await queue.IsSessionOpenAsync(booking.Slot.SessionId, cancellationToken))
        {
            return TooLate;
        }

        // All reads of a transaction see one moment, and a change since then makes it run again.
        if (!await bookings.SaveStatusAsync(booking, cancellationToken))
        {
            throw new InvalidOperationException("The booking has changed inside of its own transaction.");
        }

        // An undo removes the change from the booking, so the audit log is the only place that still has it.
        var action = command.Undo ? "BOOKING_STATUS_UNDONE" : BookingAudit.ActionOf(booking.Status);
        transaction.Audit(new AuditEntry(action, "booking", booking.Id, "status"));
        if (request is not null)
        {
            // Otherwise the patient gets the link twice when the visit is done again.
            transaction.TakeBack(request);
        }

        if (booking.DoneAt is not null)
        {
            transaction.Publish(BookingEvents.ReviewRequest(booking));
        }

        return Result.Success();
    }
}
