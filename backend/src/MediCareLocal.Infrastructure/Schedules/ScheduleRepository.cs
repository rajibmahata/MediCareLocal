using MediCareLocal.Application.Schedules;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Schedules;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Bookings;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Schedules;

/// <summary>
/// The caller is checked where a link or a list is read. The other methods get a link or a session that was
/// found that way, and they look at all clinics of the doctor, because that is what BR-4 is about.
/// </summary>
internal sealed class ScheduleRepository(IMongoDatabase database, MongoSession session, TenantFilter tenant, TimeProvider time)
    : IScheduleRepository
{
    // Far more than any doctor has, or any clinic in the longest period that can be asked for.
    private const int MostLinks = 200;
    private const int MostSessions = 10_000;

    private static readonly TenantFields<AffiliationDocument> LinkOwners =
        new() { Clinic = link => link.ClinicId, Doctor = link => link.DoctorId };

    private static readonly TenantFields<SessionDocument> SessionOwners =
        new() { Clinic = stored => stored.ClinicId, Doctor = stored => stored.DoctorId };

    private readonly IMongoCollection<AffiliationDocument> _links =
        database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection);

    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);

    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    private readonly IMongoCollection<SessionTemplateDocument> _templates =
        database.GetCollection<SessionTemplateDocument>(SessionTemplateDocument.Collection);

    private readonly IMongoCollection<DayOffDocument> _daysOff = database.GetCollection<DayOffDocument>(DayOffDocument.Collection);

    private readonly IMongoCollection<SessionDocument> _sessions = database.GetCollection<SessionDocument>(SessionDocument.Collection);

    private readonly IMongoCollection<SlotDocument> _slots = database.GetCollection<SlotDocument>(SlotDocument.Collection);

    private readonly IMongoCollection<BookingDocument> _bookings = database.GetCollection<BookingDocument>(BookingDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<LinkState?> FindLinkAsync(string affiliationId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(affiliationId, out var id))
        {
            return null;
        }

        var filter = Builders<AffiliationDocument>.Filter;
        var link = await _links.Find(session.ForRead(), filter.And(filter.Eq(stored => stored.Id, id), tenant.Of(LinkOwners)))
            .FirstOrDefaultAsync(cancellationToken);
        return link is null ? null : (await StatesOfAsync(link.DoctorId, [link], cancellationToken))[0];
    }

    public async Task<VisitSession?> FindSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(sessionId, out var id))
        {
            return null;
        }

        var filter = Builders<SessionDocument>.Filter;
        var found = await _sessions.Find(session.ForRead(), filter.And(filter.Eq(stored => stored.Id, id), tenant.Of(SessionOwners)))
            .FirstOrDefaultAsync(cancellationToken);
        return found is null ? null : ToSession(found);
    }

    public async Task<IReadOnlyList<LinkState>> FindLinksAsync(string doctorId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(doctorId);
        var links = await _links.Find(session.ForRead(), link => link.DoctorId == id).Limit(MostLinks).ToListAsync(cancellationToken);
        return links.Count == 0 ? [] : await StatesOfAsync(id, links, cancellationToken);
    }

    public async Task<DoctorSchedule> FindScheduleAsync(string doctorId, CancellationToken cancellationToken)
    {
        var now = Now;
        var today = IndiaTime.DateOf(now);
        var firstDay = ScheduleText.Of(today);
        var midnight = IndiaTime.ToUtc(today, TimeOnly.MinValue);
        var id = ObjectId.Parse(doctorId);
        var handle = session.ForRead();

        // No limits here: a part of a schedule would hide an overlap. No two open sessions of a doctor overlap, and
        // nothing is planned more than a year ahead, so there is an end to them.
        var templates = await _templates.Find(handle, template => template.DoctorId == id).ToListAsync(cancellationToken);
        var daysOff = await _daysOff
            .Find(handle, Builders<DayOffDocument>.Filter.And(
                Builders<DayOffDocument>.Filter.Eq(day => day.DoctorId, id),
                Builders<DayOffDocument>.Filter.Gte(day => day.Date, firstDay)))
            .ToListAsync(cancellationToken);

        // Of the cancelled sessions, only those that were cancelled by hand change what a pattern creates.
        var sessions = await _sessions
            .Find(handle, stored => stored.DoctorId == id && stored.StartAt >= midnight
                && (stored.Status == SessionStatus.Open || stored.CancelReason == CancelReason.ByHand))
            .ToListAsync(cancellationToken);

        var links = templates.Select(LinkOf).Concat(daysOff.Select(LinkOf)).Distinct();
        return new DoctorSchedule(
            [.. links.Select(link => PatternOf(link, templates, daysOff))], [.. sessions.Select(ToSession)], now);
    }

    // Not a change that people see, so updatedAt stays as it is.
    public Task LockAsync(string doctorId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(doctorId);
        return _doctors.UpdateOneAsync(
            session.ForWrite(),
            stored => stored.Id == id,
            Builders<DoctorDocument>.Update.Inc(stored => stored.ScheduleVersion, 1),
            cancellationToken: cancellationToken);
    }

    public async Task ReplaceTemplatesAsync(
        ScheduleLink link, IReadOnlyList<WeeklyTemplate> templates, CancellationToken cancellationToken)
    {
        var affiliationId = ObjectId.Parse(link.AffiliationId);
        await _templates.DeleteManyAsync(
            session.ForWrite(), template => template.AffiliationId == affiliationId, cancellationToken: cancellationToken);
        if (templates.Count == 0)
        {
            return;
        }

        var now = Now;
        await _templates.InsertManyAsync(
            session.ForWrite(),
            templates.Select(template => new SessionTemplateDocument
            {
                Id = ObjectId.Parse(EntityId.New()),
                AffiliationId = affiliationId,
                ClinicId = ObjectId.Parse(link.ClinicId),
                DoctorId = ObjectId.Parse(link.DoctorId),
                Weekday = template.Weekday,
                StartTime = ScheduleText.Of(template.StartTime),
                EndTime = ScheduleText.Of(template.EndTime),
                SlotMinutes = template.SlotMinutes,
                ValidFrom = ScheduleText.Of(template.ValidFrom),
                ValidTo = template.ValidTo is { } last ? ScheduleText.Of(last) : null,
                CreatedAt = now,
                UpdatedAt = now,
            }),
            cancellationToken: cancellationToken);
    }

    public Task AddDayOffAsync(ScheduleLink link, DateOnly date, CancellationToken cancellationToken)
    {
        var now = Now;
        return _daysOff.InsertOneAsync(
            session.ForWrite(),
            new DayOffDocument
            {
                Id = ObjectId.Parse(EntityId.New()),
                AffiliationId = ObjectId.Parse(link.AffiliationId),
                ClinicId = ObjectId.Parse(link.ClinicId),
                DoctorId = ObjectId.Parse(link.DoctorId),
                Date = ScheduleText.Of(date),
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public Task RemoveDaysOffAsync(ScheduleLink link, DateOnly? date, CancellationToken cancellationToken)
    {
        var filter = Builders<DayOffDocument>.Filter;
        var ofLink = filter.Eq(day => day.AffiliationId, ObjectId.Parse(link.AffiliationId));
        return _daysOff.DeleteManyAsync(
            session.ForWrite(),
            date is { } one ? filter.And(ofLink, filter.Eq(day => day.Date, ScheduleText.Of(one))) : ofLink,
            cancellationToken: cancellationToken);
    }

    public async Task AddSessionsAsync(IReadOnlyList<VisitSession> sessions, CancellationToken cancellationToken)
    {
        var now = Now;
        var handle = session.ForWrite();
        await _sessions.InsertManyAsync(handle, sessions.Select(added => ToDocument(added, now)), cancellationToken: cancellationToken);
        await _slots.InsertManyAsync(handle, sessions.SelectMany(added => ToSlots(added, now)), cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlySet<string>> FindBookedAsync(IReadOnlyCollection<string> sessionIds, CancellationToken cancellationToken) =>
        sessionIds.Count == 0
            ? new HashSet<string>()
            : (await CountBookedAsync(session.ForRead(), [.. sessionIds.Select(ObjectId.Parse)], cancellationToken))
                .Keys.Select(id => id.ToString()).ToHashSet();

    public async Task CancelAsync(
        IReadOnlyCollection<string> sessionIds, CancelReason reason, string changeId, CancellationToken cancellationToken)
    {
        var now = Now;
        var ids = sessionIds.Select(ObjectId.Parse).ToList();
        var sessions = Builders<SessionDocument>.Filter;
        await _sessions.UpdateManyAsync(
            session.ForWrite(),
            sessions.And(sessions.In(stored => stored.Id, ids), sessions.Eq(stored => stored.Status, SessionStatus.Open)),
            Builders<SessionDocument>.Update
                .Set(stored => stored.Status, SessionStatus.Cancelled)
                .Set(stored => stored.CancelReason, reason)
                .Set(stored => stored.ChangeId, ObjectId.Parse(changeId))
                .Set(stored => stored.UpdatedAt, now),
            cancellationToken: cancellationToken);

        // A patient who holds or books one of them at this moment changes the same slot, so one of the two runs again.
        // A booked slot keeps its bookingId, so it can still be seen who had it.
        var slots = Builders<SlotDocument>.Filter;
        await _slots.UpdateManyAsync(
            session.ForWrite(),
            slots.In(slot => slot.SessionId, ids),
            Builders<SlotDocument>.Update
                .Set(slot => slot.Status, SlotStatus.Blocked)
                .Unset(slot => slot.HoldTokenHash)
                .Unset(slot => slot.HoldExpiresAt)
                .Set(slot => slot.UpdatedAt, now),
            cancellationToken: cancellationToken);
    }

    public async Task<WeeklyPattern?> ReadPatternAsync(string affiliationId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(affiliationId, out var id))
        {
            return null;
        }

        var filter = Builders<AffiliationDocument>.Filter;
        var link = await _links.Find(filter.And(filter.Eq(stored => stored.Id, id), tenant.Of(LinkOwners)))
            .FirstOrDefaultAsync(cancellationToken);
        if (link is null)
        {
            return null;
        }

        var firstDay = ScheduleText.Of(IndiaTime.DateOf(Now));
        var templates = await _templates.Find(template => template.AffiliationId == id).Limit(MostSessions).ToListAsync(cancellationToken);
        var daysOff = await _daysOff
            .Find(Builders<DayOffDocument>.Filter.And(
                Builders<DayOffDocument>.Filter.Eq(day => day.AffiliationId, id),
                Builders<DayOffDocument>.Filter.Gte(day => day.Date, firstDay)))
            .Limit(MostSessions)
            .ToListAsync(cancellationToken);
        return PatternOf(new ScheduleLink(affiliationId, link.ClinicId.ToString(), link.DoctorId.ToString()), templates, daysOff);
    }

    public async Task<IReadOnlyList<PlannedSession>> ReadSessionsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // An admin or the worker has no sessions. Without this check they would get those of everyone.
        if (!tenant.HasOwner)
        {
            throw new InvalidOperationException("This caller has no sessions.");
        }

        var filter = Builders<SessionDocument>.Filter;
        var found = await _sessions
            .Find(filter.And(
                tenant.Of(SessionOwners),
                filter.Gte(stored => stored.StartAt, IndiaTime.ToUtc(from, TimeOnly.MinValue)),
                filter.Lt(stored => stored.StartAt, IndiaTime.ToUtc(to.AddDays(1), TimeOnly.MinValue))))
            .SortBy(stored => stored.StartAt).ThenBy(stored => stored.Id)
            .Limit(MostSessions)
            .ToListAsync(cancellationToken);
        var booked = await CountBookedAsync(handle: null, [.. found.Select(stored => stored.Id)], cancellationToken);
        return [.. found.Select(stored => new PlannedSession(ToSession(stored), booked.GetValueOrDefault(stored.Id)))];
    }

    public async Task<CancelledSessions?> ReadChangeAsync(string changeId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(changeId);
        var found = await _sessions.Find(stored => stored.ChangeId == id)
            .SortBy(stored => stored.StartAt)
            .Limit(MostSessions)
            .ToListAsync(cancellationToken);
        if (found.Count == 0)
        {
            return null;
        }

        // The history and not the status, because some patients may have a new time already.
        List<VisitSession> sessions = [.. found.Select(ToSession)];
        var affected = await _bookings.CountDocumentsAsync(
            BookingRepository.OfSessions(sessions)
            & Builders<BookingDocument>.Filter.ElemMatch(
                booking => booking.StatusHistory, change => change.Status == BookingStatus.NeedsReschedule),
            cancellationToken: cancellationToken);
        return new CancelledSessions(sessions, (int)affected);
    }

    public async Task<IReadOnlyList<string>> ReadDoctorsWithPatternAsync(CancellationToken cancellationToken)
    {
        using var ids = await _templates.DistinctAsync(
            template => template.DoctorId, Builders<SessionTemplateDocument>.Filter.Empty, cancellationToken: cancellationToken);
        return [.. (await ids.ToListAsync(cancellationToken)).Select(id => id.ToString())];
    }

    private async Task<IReadOnlyList<LinkState>> StatesOfAsync(
        ObjectId doctorId, List<AffiliationDocument> links, CancellationToken cancellationToken)
    {
        var handle = session.ForRead();
        var doctor = await _doctors.Find(handle, stored => stored.Id == doctorId)
            .Project(stored => new { stored.VerificationStatus })
            .FirstAsync(cancellationToken);
        var clinics = await _clinics
            .Find(handle, Builders<ClinicDocument>.Filter.In(clinic => clinic.Id, links.Select(link => link.ClinicId)))
            .Project(clinic => new { clinic.Id, clinic.Status })
            .Limit(MostLinks)
            .ToListAsync(cancellationToken);
        var statuses = clinics.ToDictionary(clinic => clinic.Id, clinic => clinic.Status);
        return [.. links.Select(link => new LinkState(
            new ScheduleLink(link.Id.ToString(), link.ClinicId.ToString(), doctorId.ToString()),
            link.Status,
            statuses[link.ClinicId],
            doctor.VerificationStatus))];
    }

    private async Task<Dictionary<ObjectId, int>> CountBookedAsync(
        IClientSessionHandle? handle, List<ObjectId> sessionIds, CancellationToken cancellationToken)
    {
        if (sessionIds.Count == 0)
        {
            return [];
        }

        var filter = Builders<SlotDocument>.Filter;
        var counts = await (handle is null ? _slots.Aggregate() : _slots.Aggregate(handle))
            .Match(filter.And(filter.In(slot => slot.SessionId, sessionIds), filter.Eq(slot => slot.Status, SlotStatus.Booked)))
            .Group(slot => slot.SessionId, group => new { Id = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return counts.ToDictionary(count => count.Id, count => count.Count);
    }

    private static WeeklyPattern PatternOf(
        ScheduleLink link, List<SessionTemplateDocument> templates, List<DayOffDocument> daysOff) => new(
            link,
            [.. templates.Where(template => LinkOf(template) == link).Select(ToTemplate)
                .OrderBy(template => template.Weekday).ThenBy(template => template.StartTime).ThenBy(template => template.ValidFrom)],
            daysOff.Where(day => LinkOf(day) == link).Select(day => ScheduleText.ToDate(day.Date)).ToHashSet());

    private static ScheduleLink LinkOf(SessionTemplateDocument stored) =>
        new(stored.AffiliationId.ToString(), stored.ClinicId.ToString(), stored.DoctorId.ToString());

    private static ScheduleLink LinkOf(DayOffDocument stored) =>
        new(stored.AffiliationId.ToString(), stored.ClinicId.ToString(), stored.DoctorId.ToString());

    private static WeeklyTemplate ToTemplate(SessionTemplateDocument stored) => new(
        stored.Weekday,
        ScheduleText.ToTime(stored.StartTime),
        ScheduleText.ToTime(stored.EndTime),
        stored.SlotMinutes,
        ScheduleText.ToDate(stored.ValidFrom),
        stored.ValidTo is { } last ? ScheduleText.ToDate(last) : null);

    private static VisitSession ToSession(SessionDocument stored) => new(
        stored.Id.ToString(),
        new ScheduleLink(stored.AffiliationId.ToString(), stored.ClinicId.ToString(), stored.DoctorId.ToString()),
        ScheduleText.ToDate(stored.ServiceDate),
        stored.StartAt,
        stored.EndAt,
        stored.SlotMinutes,
        stored.FromPattern,
        stored.Status,
        stored.CancelReason);

    private static SessionDocument ToDocument(VisitSession added, DateTime now) => new()
    {
        Id = ObjectId.Parse(added.Id),
        AffiliationId = ObjectId.Parse(added.Link.AffiliationId),
        ClinicId = ObjectId.Parse(added.Link.ClinicId),
        DoctorId = ObjectId.Parse(added.Link.DoctorId),
        ServiceDate = ScheduleText.Of(added.ServiceDate),
        StartAt = added.StartAt,
        EndAt = added.EndAt,
        Mode = added.Mode,
        SlotMinutes = added.SlotMinutes,
        FromPattern = added.FromPattern,
        Status = added.Status,
        CancelReason = added.CancelReason,
        CreatedAt = now,
        UpdatedAt = now,
    };

    private static IEnumerable<SlotDocument> ToSlots(VisitSession added, DateTime now) =>
        added.SlotTimes().Select(slot => new SlotDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            SessionId = ObjectId.Parse(added.Id),
            ClinicId = ObjectId.Parse(added.Link.ClinicId),
            DoctorId = ObjectId.Parse(added.Link.DoctorId),
            ServiceDate = ScheduleText.Of(added.ServiceDate),
            StartAt = slot.StartAt,
            EndAt = slot.EndAt,
            Status = SlotStatus.Open,
            CreatedAt = now,
            UpdatedAt = now,
        });
}
