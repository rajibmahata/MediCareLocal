using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Settings;
using MediCareLocal.Application.Transactions;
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
    IBookingRepository bookings,
    IPatientRepository patients,
    HeldSlotBooking newBookings,
    BookingLimit limit,
    ISettings settings,
    ICaller caller,
    TimeProvider time)
{
    private static readonly Error TooMany = new(ErrorCode.BookingLimitReached, "This patient has too many upcoming bookings.");

    public async Task<Result<BookingView>> HandleAsync(ConfirmBooking command, CancellationToken cancellationToken)
    {
        var patientId = caller.Tenant.PatientId ?? throw new InvalidOperationException("Only a patient can book.");
        var confirmed = await unitOfWork.RunAsync(
            (transaction, cancel) => ConfirmAsync(transaction, patientId, command, cancel), cancellationToken);
        return confirmed.IsSuccess
            ? (await bookings.ReadAsync(confirmed.Value.Id, cancellationToken))!
            : confirmed.Error;
    }

    private async Task<Result<Booking>> ConfirmAsync(
        ITransaction transaction, string patientId, ConfirmBooking command, CancellationToken cancellationToken)
    {
        var key = command.IdempotencyKey.ToString();
        if (await bookings.FindByKeyAsync(patientId, key, cancellationToken) is { } earlier)
        {
            var isSame = earlier.Slot.SlotId.Equals(command.SlotId, StringComparison.OrdinalIgnoreCase)
                && earlier.BookingFor == command.BookingFor
                && earlier.RescheduledFrom is null;
            return isSame ? earlier : BookingErrors.KeyUsed;
        }

        if (await patients.FindAsync(patientId, cancellationToken) is not { Status: PatientStatus.Active } patient)
        {
            return BookingErrors.NotActive;
        }

        // Two bookings of one patient collide here, and so does the closing of the account. The second one runs
        // again and sees the first, so the key, the limit and the status that were read above are still true.
        await patients.SaveAsync(patient, cancellationToken);

        var now = time.GetUtcNow().UtcDateTime;
        if (await bookings.CountUpcomingAsync(patientId, now, cancellationToken) >= (await settings.ReadAsync(cancellationToken)).MaxUpcomingBookings)
        {
            return TooMany;
        }

        if (await limit.CountAsync(patient.Phone, cancellationToken) is { } tooManyToday)
        {
            return tooManyToday;
        }

        return await newBookings.AddAsync(
            transaction, new NewBooking(patientId, command.SlotId, command.HoldToken, command.BookingFor, key), now, cancellationToken);
    }
}
