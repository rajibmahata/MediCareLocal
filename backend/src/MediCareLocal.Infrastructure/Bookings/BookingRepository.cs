using MediCareLocal.Application.Bookings;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Schedules;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MediCareLocal.Infrastructure.Reviews;
using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Bookings;

internal sealed class BookingRepository(IMongoDatabase database, MongoSession session, TenantFilter tenant, TimeProvider time)
    : IBookingRepository
{
    private static readonly TenantFields<BookingDocument> Owners = new()
    {
        Patient = booking => booking.PatientId,
        Doctor = booking => booking.DoctorId,
        Clinic = booking => booking.ClinicId,
    };

    private readonly IMongoCollection<BookingDocument> _bookings = database.GetCollection<BookingDocument>(BookingDocument.Collection);

    private readonly IMongoCollection<SessionDocument> _sessions = database.GetCollection<SessionDocument>(SessionDocument.Collection);

    private readonly IMongoCollection<CounterDocument> _counters = database.GetCollection<CounterDocument>(CounterDocument.Collection);

    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);

    private readonly IMongoCollection<ReviewDocument> _reviews = database.GetCollection<ReviewDocument>(ReviewDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<Booking?> FindAsync(string bookingId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(bookingId, out var id))
        {
            return null;
        }

        var found = await _bookings
            .Find(session.ForRead(), Builders<BookingDocument>.Filter.Eq(booking => booking.Id, id) & tenant.Of(Owners))
            .FirstOrDefaultAsync(cancellationToken);
        return found is null ? null : ToBooking(found);
    }

    public async Task<Booking?> FindByKeyAsync(string patientId, string idempotencyKey, CancellationToken cancellationToken)
    {
        var owner = ObjectId.Parse(patientId);
        var found = await _bookings
            .Find(session.ForRead(), booking => booking.PatientId == owner && booking.IdempotencyKey == idempotencyKey)
            .FirstOrDefaultAsync(cancellationToken);
        return found is null ? null : ToBooking(found);
    }

    public async Task<int> CountUpcomingAsync(string patientId, DateTime now, CancellationToken cancellationToken)
    {
        var owner = ObjectId.Parse(patientId);
        return (int)await _bookings.CountDocumentsAsync(
            session.ForRead(),
            booking => booking.PatientId == owner && booking.StartAt > now && booking.Status == BookingStatus.Confirmed,
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<Booking>> FindUpcomingAsync(string patientId, DateTime now, CancellationToken cancellationToken)
    {
        // No limit: a booking that is left out would stay after the account has closed.
        var owner = ObjectId.Parse(patientId);
        var found = await _bookings
            .Find(
                session.ForRead(),
                booking => booking.PatientId == owner && (booking.StartAt > now || booking.Status == BookingStatus.NeedsReschedule))
            .ToListAsync(cancellationToken);
        return [.. found.Select(ToBooking)];
    }

    public async Task<IReadOnlyList<Booking>> FindOpenOfSessionsAsync(
        IReadOnlyCollection<VisitSession> sessions, CancellationToken cancellationToken)
    {
        if (sessions.Count == 0)
        {
            return [];
        }

        // No limit: a booking that is left out would stay in a session that is cancelled.
        var filter = Builders<BookingDocument>.Filter;
        var found = await _bookings
            .Find(session.ForRead(), filter.And(
                OfSessions(sessions), filter.In(booking => booking.Status, Booking.Open), tenant.Of(Owners)))
            .ToListAsync(cancellationToken);
        return [.. found.Select(ToBooking)];
    }

    public async Task<int> NextSerialNumberAsync(BookedSlot slot, CancellationToken cancellationToken)
    {
        var now = Now;
        var key = $"serial:{slot.DoctorId}:{slot.ClinicId}:{ScheduleText.Of(slot.ServiceDate)}";
        var counter = await _counters.FindOneAndUpdateAsync<CounterDocument>(
            session.ForWrite(),
            stored => stored.Id == key,
            Builders<CounterDocument>.Update
                .Inc(stored => stored.Value, 1)
                .Set(stored => stored.UpdatedAt, now)
                .SetOnInsert(stored => stored.CreatedAt, now)
                .SetOnInsert(stored => stored.SchemaVersion, 1),
            new FindOneAndUpdateOptions<CounterDocument> { IsUpsert = true, ReturnDocument = ReturnDocument.After },
            cancellationToken);
        return counter.Value;
    }

    public Task AddAsync(Booking booking, CancellationToken cancellationToken)
    {
        var now = Now;
        return _bookings.InsertOneAsync(
            session.ForWrite(),
            new BookingDocument
            {
                Id = ObjectId.Parse(booking.Id),
                PatientId = ObjectId.Parse(booking.PatientId),
                ClinicId = ObjectId.Parse(booking.Slot.ClinicId),
                DoctorId = ObjectId.Parse(booking.Slot.DoctorId),
                SessionId = ObjectId.Parse(booking.Slot.SessionId),
                SlotId = ObjectId.Parse(booking.Slot.SlotId),
                ServiceDate = ScheduleText.Of(booking.Slot.ServiceDate),
                StartAt = booking.Slot.StartAt,
                SerialNumber = booking.SerialNumber,
                BookingFor = booking.BookingFor,
                Status = booking.Status,
                StatusHistory = booking.History,
                SlotActive = booking.KeepsSlot,
                IdempotencyKey = booking.IdempotencyKey,
                RescheduledFrom = booking.RescheduledFrom is { } old ? ObjectId.Parse(old) : null,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public async Task<bool> SaveStatusAsync(Booking booking, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(booking.Id);
        var before = booking.LoadedStatus;
        var filter = Builders<BookingDocument>.Filter;
        var saved = await _bookings.UpdateOneAsync(
            session.ForWrite(),
            filter.Eq(stored => stored.Id, id) & filter.Eq(stored => stored.Status, before) & tenant.Of(Owners),
            Builders<BookingDocument>.Update
                .Set(stored => stored.Status, booking.Status)
                .Set(stored => stored.StatusHistory, booking.History)
                .Set(stored => stored.SlotActive, booking.KeepsSlot)
                .Set(stored => stored.UpdatedAt, Now),
            cancellationToken: cancellationToken);
        if (saved.MatchedCount == 0)
        {
            return false;
        }

        // A change of the session at the same moment writes the session too, so one of the two runs again and sees
        // the other. This is not a change of the session that people see, so updatedAt stays as it is.
        var sessionId = ObjectId.Parse(booking.Slot.SessionId);
        await _sessions.UpdateOneAsync(
            session.ForWrite(),
            stored => stored.Id == sessionId,
            Builders<SessionDocument>.Update.Inc(stored => stored.QueueVersion, 1),
            cancellationToken: cancellationToken);
        return true;
    }

    public async Task<BookingView?> ReadAsync(string bookingId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(bookingId, out var id))
        {
            return null;
        }

        var filter = Builders<BookingDocument>.Filter;
        var found = await _bookings.Find(filter.And(filter.Eq(booking => booking.Id, id), tenant.Of(Owners)))
            .Limit(1)
            .ToListAsync(cancellationToken);
        return await WithNamesAsync(found, cancellationToken) is [var view] ? view : null;
    }

    public async Task<IReadOnlyList<BookingView>> ReadPageAsync(Booking? after, int most, CancellationToken cancellationToken)
    {
        var filter = Builders<BookingDocument>.Filter;
        var page = tenant.Of(Owners);
        if (after is not null)
        {
            // The id counts too, because two visits can start at the same time.
            var (startAt, id) = (after.Slot.StartAt, ObjectId.Parse(after.Id));
            page &= filter.Lt(booking => booking.StartAt, startAt)
                | (filter.Eq(booking => booking.StartAt, startAt) & filter.Lt(booking => booking.Id, id));
        }

        var found = await _bookings.Find(page)
            .Sort(Builders<BookingDocument>.Sort.Descending(booking => booking.StartAt).Descending(booking => booking.Id))
            .Limit(most)
            .ToListAsync(cancellationToken);
        return await WithNamesAsync(found, cancellationToken);
    }

    /// <summary>The bookings of sessions at one clinic. The doctor, the clinic and the dates are there for the index.</summary>
    internal static FilterDefinition<BookingDocument> OfSessions(IReadOnlyCollection<VisitSession> sessions)
    {
        var filter = Builders<BookingDocument>.Filter;
        var link = sessions.Select(one => one.Link).Distinct().Single();
        return filter.And(
            filter.Eq(booking => booking.DoctorId, ObjectId.Parse(link.DoctorId)),
            filter.Eq(booking => booking.ClinicId, ObjectId.Parse(link.ClinicId)),
            filter.In(booking => booking.ServiceDate, sessions.Select(one => ScheduleText.Of(one.ServiceDate)).Distinct()),
            filter.In(booking => booking.SessionId, sessions.Select(one => ObjectId.Parse(one.Id))));
    }

    internal static Booking ToBooking(BookingDocument stored) => new(
        stored.Id.ToString(),
        stored.PatientId.ToString(),
        new BookedSlot(
            stored.SlotId.ToString(),
            stored.SessionId.ToString(),
            stored.ClinicId.ToString(),
            stored.DoctorId.ToString(),
            ScheduleText.ToDate(stored.ServiceDate),
            stored.StartAt),
        stored.SerialNumber,
        stored.BookingFor,
        stored.IdempotencyKey,
        stored.StatusHistory,
        stored.RescheduledFrom?.ToString());

    /// <summary>The names are not stored in the booking, so a corrected name counts for old bookings too.</summary>
    private async Task<IReadOnlyList<BookingView>> WithNamesAsync(List<BookingDocument> found, CancellationToken cancellationToken)
    {
        if (found.Count == 0)
        {
            return [];
        }

        var doctorIds = found.Select(booking => booking.DoctorId).Distinct();
        var doctors = await _doctors.Find(Builders<DoctorDocument>.Filter.In(doctor => doctor.Id, doctorIds))
            .Project(doctor => new { doctor.Id, doctor.Name })
            .ToListAsync(cancellationToken);
        var clinicIds = found.Select(booking => booking.ClinicId).Distinct();
        var clinics = await _clinics.Find(Builders<ClinicDocument>.Filter.In(clinic => clinic.Id, clinicIds))
            .Project(clinic => new { clinic.Id, clinic.Name, clinic.Address })
            .ToListAsync(cancellationToken);
        var now = Now;
        var bookings = found.Select(ToBooking).ToList();
        var toReview = bookings.Where(booking => booking.IsInReviewTime(now)).Select(booking => ObjectId.Parse(booking.Id)).ToList();
        var reviewed = toReview.Count == 0
            ? []
            : await _reviews.Find(Builders<ReviewDocument>.Filter.In(review => review.BookingId, toReview))
                .Project(review => review.BookingId)
                .ToListAsync(cancellationToken);
        var canReview = toReview.Except(reviewed).Select(id => id.ToString()).ToHashSet();
        var (doctorOf, clinicOf) = (doctors.ToDictionary(doctor => doctor.Id), clinics.ToDictionary(clinic => clinic.Id));
        return
        [
            .. found.Zip(bookings, (stored, booking) => new BookingView(
                booking,
                doctorOf[stored.DoctorId].Name,
                clinicOf[stored.ClinicId].Name,
                clinicOf[stored.ClinicId].Address,
                canReview.Contains(booking.Id))),
        ];
    }
}
