using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Schedules;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// Everything here takes part in the transaction of the unit of work, apart from the methods that start with Read.
/// Those, <see cref="FindAsync"/> and <see cref="SaveStatusAsync"/> reach only bookings of the patient, doctor or
/// clinic that calls. The others get the id of the patient from the use case.
/// </summary>
public interface IBookingRepository
{
    /// <summary>The booking, when it belongs to the patient or the clinic that calls.</summary>
    Task<Booking?> FindAsync(string bookingId, CancellationToken cancellationToken);

    Task<Booking?> FindByKeyAsync(string patientId, string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>How many confirmed bookings of the patient start after this moment.</summary>
    Task<int> CountUpcomingAsync(string patientId, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Every booking of the patient that starts after this moment, whatever its status is, and those that need a new
    /// time, because their visit never starts.
    /// </summary>
    Task<IReadOnlyList<Booking>> FindUpcomingAsync(string patientId, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// The bookings of these sessions that are not closed: CONFIRMED, WAITING and IN_PROGRESS. The sessions were found
    /// for the caller, and can be at one clinic only.
    /// </summary>
    Task<IReadOnlyList<Booking>> FindOpenOfSessionsAsync(IReadOnlyCollection<VisitSession> sessions, CancellationToken cancellationToken);

    /// <summary>The next number for this doctor, clinic and date. A number that was given once never comes again.</summary>
    Task<int> NextSerialNumberAsync(BookedSlot slot, CancellationToken cancellationToken);

    Task AddAsync(Booking booking, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the new status, when the booking still has the one it had before. It also raises <c>queueVersion</c> of the
    /// session, so that it collides with a change of the session.
    /// </summary>
    /// <returns>False when somebody else has changed it.</returns>
    Task<bool> SaveStatusAsync(Booking booking, CancellationToken cancellationToken);

    Task<BookingView?> ReadAsync(string bookingId, CancellationToken cancellationToken);

    /// <summary>The bookings of the caller with the latest visit first.</summary>
    /// <param name="after">The last one of the page before. Empty for the first page.</param>
    /// <param name="most">Not more than this many.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<IReadOnlyList<BookingView>> ReadPageAsync(Booking? after, int most, CancellationToken cancellationToken);
}

/// <summary>A booking with the names that people see.</summary>
/// <param name="Booking">The visit.</param>
/// <param name="DoctorName">As it is now.</param>
/// <param name="ClinicName">As it is now.</param>
/// <param name="ClinicAddress">As it is now.</param>
/// <param name="CanReview">The visit is done, not longer than 30 days ago, and has no review.</param>
public sealed record BookingView(Booking Booking, string DoctorName, string ClinicName, ClinicAddress ClinicAddress, bool CanReview);
