using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <summary>Closes bookings as a part of another change, in its transaction, and frees their times.</summary>
public sealed class BookingCancellation(IBookingRepository bookings, ISlotRepository slots)
{
    /// <summary>
    /// Cancels every booking of the patient that has not started, and frees the times. A visit that is going on or
    /// is over stays as it is.
    /// </summary>
    internal async Task CancelUpcomingAsync(
        ITransaction transaction, string patientId, DateTime now, CancellationToken cancellationToken)
    {
        foreach (var booking in await bookings.FindUpcomingAsync(patientId, now, cancellationToken))
        {
            await CancelAsync(transaction, booking, now, cancellationToken);
        }
    }

    /// <param name="transaction">Of the unit of work.</param>
    /// <param name="booking">As it was read in this transaction.</param>
    /// <param name="now">The time of the change.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False when the status does not allow it. Then nothing has changed.</returns>
    internal async Task<bool> CancelAsync(
        ITransaction transaction, Booking booking, DateTime now, CancellationToken cancellationToken)
    {
        var keptSlot = booking.KeepsSlot;
        if (!booking.Cancel(now))
        {
            return false;
        }

        await SaveClosedAsync(transaction, booking, keptSlot, "BOOKING_CANCELLED", cancellationToken);
        transaction.Publish(BookingEvents.Cancelled(booking.Id));
        return true;
    }

    /// <summary>Closes a booking whose place a new one takes. The new one tells the people about both.</summary>
    /// <inheritdoc cref="CancelAsync"/>
    internal async Task<bool> RescheduleAsync(
        ITransaction transaction, Booking booking, DateTime now, CancellationToken cancellationToken)
    {
        var keptSlot = booking.KeepsSlot;
        if (!booking.Reschedule(now))
        {
            return false;
        }

        await SaveClosedAsync(transaction, booking, keptSlot, "BOOKING_RESCHEDULED", cancellationToken);
        return true;
    }

    private async Task SaveClosedAsync(
        ITransaction transaction, Booking booking, bool keptSlot, string action, CancellationToken cancellationToken)
    {
        // All reads of a transaction see one moment, and a change since then makes it run again.
        if (!await bookings.SaveStatusAsync(booking, cancellationToken))
        {
            throw new InvalidOperationException("The booking has changed inside of its own transaction.");
        }

        transaction.Audit(new AuditEntry(action, "booking", booking.Id, "status"));
        if (keptSlot && await slots.FreeBookedAsync(booking.Slot.SlotId, booking.Id, cancellationToken))
        {
            transaction.Audit(new AuditEntry("SLOT_FREED", "slot", booking.Slot.SlotId, "status", "bookingId"));
        }
    }
}
