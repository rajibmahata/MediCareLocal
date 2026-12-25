using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <param name="PatientId">Whose booking it is.</param>
/// <param name="SlotId">The slot that is held.</param>
/// <param name="HoldToken">The proof of the hold.</param>
/// <param name="BookingFor">The patient, or somebody of the family.</param>
/// <param name="IdempotencyKey">Of the request.</param>
/// <param name="Replaces">The booking whose place the new one takes. Empty for a first booking.</param>
internal sealed record NewBooking(
    string PatientId, string SlotId, string HoldToken, BookingFor BookingFor, string IdempotencyKey, Booking? Replaces = null);

/// <summary>Turns a hold into a booking with a serial number and its message, as a part of a transaction.</summary>
public sealed class HeldSlotBooking(ISlotRepository slots, IBookingRepository bookings, ISecrets secrets)
{
    private static readonly Error NotVisible = new(ErrorCode.SlotUnavailable, "This slot can no longer be booked.");
    private static readonly Error Started = new(ErrorCode.SlotUnavailable, "This visit has started.");
    private static readonly Error Expired = new(ErrorCode.HoldExpired, "The hold is over.");
    private static readonly Error NoHold = new(ErrorCode.HoldInvalid, "This token does not hold this slot.");

    internal async Task<Result<Booking>> AddAsync(
        ITransaction transaction, NewBooking request, DateTime now, CancellationToken cancellationToken)
    {
        var tokenHash = secrets.Hash(HoldSecrets.Token, request.HoldToken);
        var bookingId = EntityId.New();
        if (await slots.BookAsync(request.SlotId, tokenHash, bookingId, now, cancellationToken) is not { } slot)
        {
            return await slots.WhyNotBookedAsync(request.SlotId, tokenHash, now, cancellationToken) switch
            {
                HoldProblem.Expired => Expired,
                HoldProblem.Started => Started,
                _ => NoHold,
            };
        }

        if (request.Replaces is { } old && (old.Slot.DoctorId, old.Slot.ClinicId) != (slot.DoctorId, slot.ClinicId))
        {
            return BookingErrors.OtherDoctor;
        }

        // The doctor, the clinic or their link may have been suspended or ended since the hold.
        if (!await slots.IsPublicAsync(slot.SlotId, cancellationToken))
        {
            return NotVisible;
        }

        await slots.RemoveOwnersAsync(slot.SlotId, tokenHash, cancellationToken);
        var serialNumber = await bookings.NextSerialNumberAsync(slot, cancellationToken);
        var booking = Booking.Confirm(
            bookingId, request.PatientId, slot, serialNumber, request.BookingFor, request.IdempotencyKey, now, request.Replaces?.Id);
        await bookings.AddAsync(booking, cancellationToken);
        transaction.Audit(new AuditEntry("SLOT_BOOKED", "slot", slot.SlotId, "status", "bookingId"));
        transaction.Audit(new AuditEntry("BOOKING_CONFIRMED", "booking", bookingId, "status", "serialNumber"));
        transaction.Publish(BookingEvents.Confirmed(bookingId));
        return booking;
    }
}
