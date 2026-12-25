using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Settings;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <param name="SlotId">The slot that is held.</param>
/// <param name="HoldToken">The proof of the hold.</param>
/// <param name="BookingFor">The patient, or somebody of the family.</param>
/// <param name="IdempotencyKey">A new one for each booking, and the same one when the app tries again.</param>
public sealed record ConfirmBooking(string SlotId, string HoldToken, BookingFor BookingFor, Guid IdempotencyKey);

/// <summary>Turns a hold into a booking with a serial number. All of it is saved, or nothing.</summary>
public sealed class ConfirmBookingHandler(
    IUnitOfWork unitOfWork,
    ISlotRepository slots,
    IBookingRepository bookings,
    IPatientRepository patients,
    ISettings settings,
    ISecrets secrets,
    ICaller caller,
    TimeProvider time)
{
    private static readonly Error NotActive = new(ErrorCode.Forbidden, "The account of this patient is not active.");
    private static readonly Error TooMany = new(ErrorCode.BookingLimitReached, "This patient has too many upcoming bookings.");
    private static readonly Error NotVisible = new(ErrorCode.SlotUnavailable, "This slot can no longer be booked.");
    private static readonly Error Started = new(ErrorCode.SlotUnavailable, "This visit has started.");
    private static readonly Error Expired = new(ErrorCode.HoldExpired, "The hold is over.");
    private static readonly Error NoHold = new(ErrorCode.HoldInvalid, "This token does not hold this slot.");

    private static readonly Error KeyUsed = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["idempotency-Key"] = "This key was used for another booking." },
    };

    public async Task<Result<BookingView>> HandleAsync(ConfirmBooking command, CancellationToken cancellationToken)
    {
        var patientId = caller.Tenant.PatientId ?? throw new InvalidOperationException("Only a patient can book.");
        var tokenHash = secrets.Hash(HoldSecrets.Token, command.HoldToken);
        var confirmed = await unitOfWork.RunAsync(
            (transaction, cancel) => ConfirmAsync(transaction, patientId, tokenHash, command, cancel), cancellationToken);
        return confirmed.IsSuccess
            ? (await bookings.ReadAsync(confirmed.Value.Id, cancellationToken))!
            : confirmed.Error;
    }

    private async Task<Result<Booking>> ConfirmAsync(
        ITransaction transaction, string patientId, string tokenHash, ConfirmBooking command, CancellationToken cancellationToken)
    {
        var key = command.IdempotencyKey.ToString();
        if (await bookings.FindByKeyAsync(patientId, key, cancellationToken) is { } earlier)
        {
            var isSame = earlier.Slot.SlotId.Equals(command.SlotId, StringComparison.OrdinalIgnoreCase) && earlier.BookingFor == command.BookingFor;
            return isSame ? earlier : KeyUsed;
        }

        if (await patients.FindAsync(patientId, cancellationToken) is not { Status: PatientStatus.Active } patient)
        {
            return NotActive;
        }

        // Two bookings of one patient collide here, and so does the closing of the account. The second one runs
        // again and sees the first, so the key, the limit and the status that were read above are still true.
        await patients.SaveAsync(patient, cancellationToken);

        var now = time.GetUtcNow().UtcDateTime;
        if (await bookings.CountUpcomingAsync(patientId, now, cancellationToken) >= (await settings.ReadAsync(cancellationToken)).MaxUpcomingBookings)
        {
            return TooMany;
        }

        var bookingId = EntityId.New();
        if (await slots.BookAsync(command.SlotId, tokenHash, bookingId, now, cancellationToken) is not { } slot)
        {
            return await slots.WhyNotBookedAsync(command.SlotId, tokenHash, now, cancellationToken) switch
            {
                HoldProblem.Expired => Expired,
                HoldProblem.Started => Started,
                _ => NoHold,
            };
        }

        // The doctor, the clinic or their link may have been suspended or ended since the hold.
        if (!await slots.IsPublicAsync(slot.SlotId, cancellationToken))
        {
            return NotVisible;
        }

        await slots.RemoveOwnersAsync(slot.SlotId, tokenHash, cancellationToken);
        var serialNumber = await bookings.NextSerialNumberAsync(slot, cancellationToken);
        var booking = Booking.Confirm(bookingId, patientId, slot, serialNumber, command.BookingFor, key, now);
        await bookings.AddAsync(booking, cancellationToken);
        transaction.Audit(new AuditEntry("SLOT_BOOKED", "slot", slot.SlotId, "status", "bookingId"));
        transaction.Audit(new AuditEntry("BOOKING_CONFIRMED", "booking", bookingId, "status", "serialNumber"));
        transaction.Publish(BookingEvents.Confirmed(bookingId));
        return booking;
    }
}
