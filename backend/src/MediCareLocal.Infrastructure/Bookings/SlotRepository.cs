using MediCareLocal.Application.Bookings;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Bookings;

/// <summary>No tenant filter here: a hold needs no login, and its token is the proof.</summary>
internal sealed class SlotRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : ISlotRepository
{
    private readonly IMongoCollection<SlotDocument> _slots = database.GetCollection<SlotDocument>(SlotDocument.Collection);

    private readonly IMongoCollection<HoldOwnerDocument> _owners =
        database.GetCollection<HoldOwnerDocument>(HoldOwnerDocument.Collection);

    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    private readonly IMongoCollection<ClinicDocument> _clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);

    private readonly IMongoCollection<AffiliationDocument> _links =
        database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection);

    public async Task<bool> HoldAsync(NewHold hold, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(hold.SlotId, out var id))
        {
            return false;
        }

        var changed = await _slots.UpdateOneAsync(
            session.ForWrite(),
            Builders<SlotDocument>.Filter.Eq(slot => slot.Id, id) & SlotFilters.FreeAt(hold.HeldAt),
            Builders<SlotDocument>.Update
                .Set(slot => slot.Status, SlotStatus.Held)
                .Set(slot => slot.HoldTokenHash, hold.TokenHash)
                .Set(slot => slot.HoldExpiresAt, hold.ExpiresAt)
                .Set(slot => slot.UpdatedAt, hold.HeldAt),
            cancellationToken: cancellationToken);
        return changed.MatchedCount == 1;
    }

    public async Task<bool> IsPublicAsync(string slotId, CancellationToken cancellationToken)
    {
        var handle = session.ForRead();
        var id = ObjectId.Parse(slotId);
        var place = await _slots.Find(handle, slot => slot.Id == id)
            .Project(slot => new { slot.ClinicId, slot.DoctorId })
            .FirstAsync(cancellationToken);
        return await _doctors
                .Find(handle, doctor => doctor.Id == place.DoctorId && doctor.VerificationStatus == VerificationStatus.Verified)
                .AnyAsync(cancellationToken)
            && await _clinics
                .Find(handle, clinic => clinic.Id == place.ClinicId && clinic.Status == ClinicStatus.Active)
                .AnyAsync(cancellationToken)
            && await _links
                .Find(handle, link => link.ClinicId == place.ClinicId && link.DoctorId == place.DoctorId && link.Status == AffiliationStatus.Active)
                .AnyAsync(cancellationToken);
    }

    public async Task<bool> AddOwnerAsync(string ownerHash, NewHold hold, CancellationToken cancellationToken)
    {
        try
        {
            // Finds the record only when its hold is over. Otherwise the upsert tries to add a second one with the same id.
            await _owners.UpdateOneAsync(
                session.ForWrite(),
                owner => owner.Id == ownerHash && owner.ExpiresAt <= hold.HeldAt,
                Builders<HoldOwnerDocument>.Update
                    .Set(owner => owner.SlotId, ObjectId.Parse(hold.SlotId))
                    .Set(owner => owner.HoldTokenHash, hold.TokenHash)
                    .Set(owner => owner.ExpiresAt, hold.ExpiresAt)
                    .Set(owner => owner.UpdatedAt, hold.HeldAt)
                    .SetOnInsert(owner => owner.CreatedAt, hold.HeldAt)
                    .SetOnInsert(owner => owner.SchemaVersion, 1),
                new UpdateOptions { IsUpsert = true },
                cancellationToken);
            return true;
        }
        catch (MongoWriteException e) when (e.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<bool> HasOwnerAsync(string slotId, string tokenHash, CancellationToken cancellationToken) =>
        ObjectId.TryParse(slotId, out var id)
        && await _owners.Find(session.ForRead(), owner => owner.HoldTokenHash == tokenHash && owner.SlotId == id).AnyAsync(cancellationToken);

    public Task RemoveOwnersAsync(string slotId, string tokenHash, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(slotId);
        return _owners.DeleteManyAsync(
            session.ForWrite(), owner => owner.HoldTokenHash == tokenHash && owner.SlotId == id, cancellationToken: cancellationToken);
    }

    public async Task<bool> ReleaseAsync(string slotId, string tokenHash, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(slotId);
        var opened = await _slots.UpdateOneAsync(
            session.ForWrite(),
            slot => slot.Id == id && slot.Status == SlotStatus.Held && slot.HoldTokenHash == tokenHash,
            Open(time.GetUtcNow().UtcDateTime),
            cancellationToken: cancellationToken);
        return opened.MatchedCount == 1;
    }

    public async Task<BookedSlot?> BookAsync(
        string slotId, string tokenHash, string bookingId, DateTime now, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(slotId, out var id))
        {
            return null;
        }

        var booked = await _slots.FindOneAndUpdateAsync<SlotDocument>(
            session.ForWrite(),
            slot => slot.Id == id && slot.Status == SlotStatus.Held && slot.HoldTokenHash == tokenHash && slot.HoldExpiresAt > now && slot.StartAt > now,
            Builders<SlotDocument>.Update
                .Set(slot => slot.Status, SlotStatus.Booked)
                .Set(slot => slot.BookingId, ObjectId.Parse(bookingId))
                .Unset(slot => slot.HoldTokenHash)
                .Unset(slot => slot.HoldExpiresAt)
                .Set(slot => slot.UpdatedAt, now),
            cancellationToken: cancellationToken);
        return booked is null
            ? null
            : new BookedSlot(
                slotId,
                booked.SessionId.ToString(),
                booked.ClinicId.ToString(),
                booked.DoctorId.ToString(),
                ScheduleText.ToDate(booked.ServiceDate),
                booked.StartAt);
    }

    public async Task<HoldProblem> WhyNotBookedAsync(string slotId, string tokenHash, DateTime now, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(slotId, out var id))
        {
            return HoldProblem.Invalid;
        }

        var held = await _slots
            .Find(session.ForRead(), slot => slot.Id == id && slot.Status == SlotStatus.Held && slot.HoldTokenHash == tokenHash)
            .Project(slot => new { slot.HoldExpiresAt })
            .FirstOrDefaultAsync(cancellationToken);
        return held is null ? HoldProblem.Invalid
            : held.HoldExpiresAt <= now ? HoldProblem.Expired
            : HoldProblem.Started;
    }

    public async Task<bool> FreeBookedAsync(string slotId, string bookingId, CancellationToken cancellationToken)
    {
        var (id, owner) = (ObjectId.Parse(slotId), ObjectId.Parse(bookingId));
        var freed = await _slots.UpdateOneAsync(
            session.ForWrite(),
            slot => slot.Id == id && slot.Status == SlotStatus.Booked && slot.BookingId == owner,
            Open(time.GetUtcNow().UtcDateTime),
            cancellationToken: cancellationToken);
        return freed.MatchedCount == 1;
    }

    public async Task<IReadOnlyList<string>> FreeExpiredAsync(DateTime now, int most, CancellationToken cancellationToken)
    {
        var expired = await _slots.Find(session.ForRead(), SlotFilters.ExpiredAt(now))
            .Project(slot => slot.Id)
            .Limit(most)
            .ToListAsync(cancellationToken);
        if (expired.Count == 0)
        {
            return [];
        }

        // Somebody who takes one of them since the read changes the same slot, so this collides and runs again.
        await _slots.UpdateManyAsync(
            session.ForWrite(),
            Builders<SlotDocument>.Filter.In(slot => slot.Id, expired) & SlotFilters.ExpiredAt(now),
            Open(now),
            cancellationToken: cancellationToken);
        return [.. expired.Select(id => id.ToString())];
    }

    private static UpdateDefinition<SlotDocument> Open(DateTime now) => Builders<SlotDocument>.Update
        .Set(slot => slot.Status, SlotStatus.Open)
        .Unset(slot => slot.HoldTokenHash)
        .Unset(slot => slot.HoldExpiresAt)
        .Unset(slot => slot.BookingId)
        .Set(slot => slot.UpdatedAt, now);
}
