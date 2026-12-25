using MediCareLocal.Application.Bookings;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Schedules;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Bookings;

internal sealed class QueueRepository(IMongoDatabase database, MongoSession session, TenantFilter tenant) : IQueueRepository
{
    // Far more than the visits of 5 minutes that fit into one day.
    private const int MostInQueue = 1_000;
    private const int PhoneDigits = 4;

    private static readonly BookingStatus[] NotComing = [BookingStatus.Cancelled, BookingStatus.Rescheduled];

    // No patient here: a patient sees only the own bookings, and never a queue.
    private static readonly TenantFields<BookingDocument> BookingOwners =
        new() { Clinic = booking => booking.ClinicId, Doctor = booking => booking.DoctorId };

    private static readonly TenantFields<SessionDocument> SessionOwners =
        new() { Clinic = stored => stored.ClinicId, Doctor = stored => stored.DoctorId };

    private readonly IMongoCollection<BookingDocument> _bookings = database.GetCollection<BookingDocument>(BookingDocument.Collection);

    private readonly IMongoCollection<SessionDocument> _sessions = database.GetCollection<SessionDocument>(SessionDocument.Collection);

    private readonly IMongoCollection<PatientDocument> _patients = database.GetCollection<PatientDocument>(PatientDocument.Collection);

    public async Task<Booking?> FindAsync(string bookingId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(bookingId, out var id))
        {
            return null;
        }

        var found = await _bookings.Find(session.ForRead(), OwnBooking(id)).FirstOrDefaultAsync(cancellationToken);
        return found is null ? null : BookingRepository.ToBooking(found);
    }

    public Task<bool> IsSessionOpenAsync(string sessionId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(sessionId);
        return _sessions.Find(session.ForRead(), stored => stored.Id == id && stored.Status == SessionStatus.Open).AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> FindLeftOpenAsync(DateOnly today, int most, CancellationToken cancellationToken)
    {
        var filter = Builders<BookingDocument>.Filter;
        var found = await _bookings
            .Find(session.ForRead(), filter.And(
                filter.In(booking => booking.Status, Booking.AtDayEnd.Keys),
                filter.Lt(booking => booking.ServiceDate, ScheduleText.Of(today))))
            .Limit(most)
            .ToListAsync(cancellationToken);
        return [.. found.Select(BookingRepository.ToBooking)];
    }

    public async Task<IReadOnlyList<QueueEntry>?> ReadQueueAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(sessionId, out var id))
        {
            return null;
        }

        var sessions = Builders<SessionDocument>.Filter;
        var visit = await _sessions.Find(sessions.And(sessions.Eq(stored => stored.Id, id), tenant.Of(SessionOwners)))
            .Project(stored => new { stored.DoctorId, stored.ClinicId, stored.ServiceDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (visit is null)
        {
            return null;
        }

        // The doctor, the clinic and the date are there for the index. All bookings of a session have the same.
        var bookings = Builders<BookingDocument>.Filter;
        var found = await _bookings
            .Find(bookings.And(
                bookings.Eq(booking => booking.DoctorId, visit.DoctorId),
                bookings.Eq(booking => booking.ClinicId, visit.ClinicId),
                bookings.Eq(booking => booking.ServiceDate, visit.ServiceDate),
                bookings.Eq(booking => booking.SessionId, id),
                bookings.Nin(booking => booking.Status, NotComing)))
            .SortBy(booking => booking.StartAt).ThenBy(booking => booking.SerialNumber)
            .Limit(MostInQueue)
            .ToListAsync(cancellationToken);
        return await WithPatientsAsync(found, cancellationToken);
    }

    public async Task<QueueEntry?> ReadEntryAsync(string bookingId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(bookingId, out var id))
        {
            return null;
        }

        var found = await _bookings.Find(OwnBooking(id)).Limit(1).ToListAsync(cancellationToken);
        return await WithPatientsAsync(found, cancellationToken) is [var entry] ? entry : null;
    }

    private FilterDefinition<BookingDocument> OwnBooking(ObjectId id)
    {
        var filter = Builders<BookingDocument>.Filter;
        return filter.And(filter.Eq(booking => booking.Id, id), tenant.Of(BookingOwners));
    }

    /// <summary>The whole phone number never leaves this method, and a closed account shows nothing about the person.</summary>
    private async Task<IReadOnlyList<QueueEntry>> WithPatientsAsync(List<BookingDocument> found, CancellationToken cancellationToken)
    {
        if (found.Count == 0)
        {
            return [];
        }

        var filter = Builders<PatientDocument>.Filter;
        var active = await _patients
            .Find(filter.And(
                filter.In(patient => patient.Id, found.Select(booking => booking.PatientId).Distinct()),
                filter.Eq(patient => patient.Status, PatientStatus.Active)))
            .Project(patient => new { patient.Id, patient.Name, patient.Phone })
            .Limit(MostInQueue)
            .ToListAsync(cancellationToken);
        var patients = active.ToDictionary(patient => patient.Id);
        return
        [
            .. found.Select(booking =>
            {
                var patient = patients.GetValueOrDefault(booking.PatientId);
                return new QueueEntry(BookingRepository.ToBooking(booking), patient?.Name ?? "", patient?.Phone[^PhoneDigits..]);
            }),
        ];
    }
}
