using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <param name="BookingId">The booking to move.</param>
/// <param name="SlotId">The new slot, which is held.</param>
/// <param name="HoldToken">The proof of the hold.</param>
/// <param name="IdempotencyKey">A new one for each move, and the same one when the app tries again.</param>
public sealed record RescheduleBooking(string BookingId, string SlotId, string HoldToken, Guid IdempotencyKey);

/// <summary>
/// Moves a booking to another time of the same doctor and clinic: the old booking closes, its time is free, and a
/// new booking gets a new serial number. All of it is saved, or the old booking stays as it was.
/// </summary>
public sealed class RescheduleBookingHandler(
    IUnitOfWork unitOfWork,
    IBookingRepository bookings,
    IPatientRepository patients,
    BookingCancellation cancellation,
    HeldSlotBooking newBookings,
    BookingLimit limit,
    ICaller caller,
    TimeProvider time)
{
    public async Task<Result<BookingView>> HandleAsync(RescheduleBooking command, CancellationToken cancellationToken)
    {
        var patientId = caller.Tenant.PatientId ?? throw new InvalidOperationException("Only a patient can move a booking.");
        var moved = await unitOfWork.RunAsync(
            (transaction, cancel) => MoveAsync(transaction, patientId, command, cancel), cancellationToken);
        return moved.IsSuccess
            ? (await bookings.ReadAsync(moved.Value.Id, cancellationToken))!
            : moved.Error;
    }

    private async Task<Result<Booking>> MoveAsync(
        ITransaction transaction, string patientId, RescheduleBooking command, CancellationToken cancellationToken)
    {
        if (await bookings.FindAsync(command.BookingId, cancellationToken) is not { } old)
        {
            return BookingErrors.NotFound;
        }

        var key = command.IdempotencyKey.ToString();
        if (await bookings.FindByKeyAsync(patientId, key, cancellationToken) is { } earlier)
        {
            var isSame = earlier.Slot.SlotId.Equals(command.SlotId, StringComparison.OrdinalIgnoreCase) && earlier.RescheduledFrom == old.Id;
            return isSame ? earlier : BookingErrors.KeyUsed;
        }

        if (await patients.FindAsync(patientId, cancellationToken) is not { Status: PatientStatus.Active } patient)
        {
            return BookingErrors.NotActive;
        }

        // Collides with every other booking of this patient, and with the closing of the account, as in ConfirmBooking.
        await patients.SaveAsync(patient, cancellationToken);

        var now = time.GetUtcNow().UtcDateTime;
        if (old.IsTooLateForPatient(now))
        {
            return BookingErrors.Started;
        }

        // A move that the doctor caused does not count. The number of upcoming bookings is not checked, because one ends.
        var isOwnWish = old.Status != BookingStatus.NeedsReschedule;
        if (!await cancellation.RescheduleAsync(transaction, old, now, cancellationToken))
        {
            return BookingErrors.WrongStatus;
        }

        if (isOwnWish && await limit.CountAsync(patient.Phone, cancellationToken) is { } tooMany)
        {
            return tooMany;
        }

        return await newBookings.AddAsync(
            transaction, new NewBooking(patientId, command.SlotId, command.HoldToken, old.BookingFor, key, old), now, cancellationToken);
    }
}
