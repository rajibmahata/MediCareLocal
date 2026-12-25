using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Bookings;

/// <summary>Cancels bookings as a part of another change, in its transaction.</summary>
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
            var keptSlot = booking.KeepsSlot;
            if (!booking.Cancel(now))
            {
                continue;
            }

            // All reads of a transaction see one moment, and a change since then makes it run again.
            if (!await bookings.SaveStatusAsync(booking, cancellationToken))
            {
                throw new InvalidOperationException("The booking has changed inside of its own transaction.");
            }

            transaction.Audit(new AuditEntry("BOOKING_CANCELLED", "booking", booking.Id, "status"));
            transaction.Publish(BookingEvents.Cancelled(booking.Id));
            if (keptSlot && await slots.FreeBookedAsync(booking.Slot.SlotId, booking.Id, cancellationToken))
            {
                transaction.Audit(new AuditEntry("SLOT_FREED", "slot", booking.Slot.SlotId, "status", "bookingId"));
            }
        }
    }
}
