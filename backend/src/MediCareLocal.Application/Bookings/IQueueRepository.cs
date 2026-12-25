using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// The bookings of a day, for the people at the clinic and for the worker. Methods with Read need no transaction, and
/// are only to show something. The others take part in the unit of work.
/// </summary>
public interface IQueueRepository
{
    /// <summary>A booking of the clinic or the doctor who calls.</summary>
    Task<Booking?> FindAsync(string bookingId, CancellationToken cancellationToken);

    /// <summary>False when the doctor has cancelled the session.</summary>
    Task<bool> IsSessionOpenAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>For the worker: bookings that are still open after their date.</summary>
    /// <param name="today">In India. Only bookings of earlier dates count.</param>
    /// <param name="most">Not more than this many.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<IReadOnlyList<Booking>> FindLeftOpenAsync(DateOnly today, int most, CancellationToken cancellationToken);

    /// <summary>
    /// Who comes to a session of the clinic or the doctor who calls, by time and then by serial number. Bookings that
    /// are cancelled or moved to another time are left out.
    /// </summary>
    /// <returns>Null when the caller has no such session.</returns>
    Task<IReadOnlyList<QueueEntry>?> ReadQueueAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>One line of the queue.</summary>
    Task<QueueEntry?> ReadEntryAsync(string bookingId, CancellationToken cancellationToken);
}

/// <param name="Booking">The visit.</param>
/// <param name="PatientName">Of the account. Empty when the account is closed.</param>
/// <param name="PhoneLast4">Tells two people with the same name apart. Nothing when the account is closed.</param>
public sealed record QueueEntry(Booking Booking, string PatientName, string? PhoneLast4);
