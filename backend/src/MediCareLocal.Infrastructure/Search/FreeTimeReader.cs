using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Bookings;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Search;

/// <summary>No tenant filter here: everyone may see free times.</summary>
internal sealed class FreeTimeReader(IMongoDatabase database) : IFreeTimes
{
    // More than one day has: 24 hours of the shortest visits.
    private const int MostSlotsOfADay = 300;

    private const string Next = "next";

    private readonly IMongoCollection<SlotDocument> _slots = database.GetCollection<SlotDocument>(SlotDocument.Collection);

    private readonly IMongoCollection<AffiliationDocument> _links =
        database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection);

    public async Task<IReadOnlyDictionary<Workplace, DateTime>> NextAsync(
        IReadOnlyCollection<Workplace> places, DateTime now, CancellationToken cancellationToken)
    {
        if (places.Count == 0)
        {
            return new Dictionary<Workplace, DateTime>();
        }

        // The database looks up the first free slot of each link, so it reads only one slot for each.
        var filter = Builders<AffiliationDocument>.Filter;
        var firstFree = new BsonDocument("$lookup", new BsonDocument
        {
            ["from"] = SlotDocument.Collection,
            ["let"] = new BsonDocument { ["clinicId"] = "$clinicId", ["doctorId"] = "$doctorId" },
            ["pipeline"] = new BsonArray
            {
                new BsonDocument("$match", new BsonDocument("$expr", new BsonDocument("$and", new BsonArray
                {
                    new BsonDocument("$eq", new BsonArray { "$doctorId", "$$doctorId" }),
                    new BsonDocument("$eq", new BsonArray { "$clinicId", "$$clinicId" }),
                }))),
                new BsonDocument("$match", IsFree(now).Render(
                    new(BsonSerializer.LookupSerializer<SlotDocument>(), BsonSerializer.SerializerRegistry))),
                new BsonDocument("$sort", new BsonDocument("startAt", 1)),
                new BsonDocument("$limit", 1),
                new BsonDocument("$project", new BsonDocument { ["_id"] = 0, ["startAt"] = 1 }),
            },
            ["as"] = Next,
        });
        var found = await _links.Aggregate(new AggregateOptions { MaxTime = ClinicSearch.LongestQuery })
            .Match(filter.In(link => link.ClinicId, places.Select(place => ObjectId.Parse(place.ClinicId)).Distinct())
                & filter.In(link => link.DoctorId, places.Select(place => ObjectId.Parse(place.DoctorId)).Distinct())
                & filter.Eq(link => link.Status, AffiliationStatus.Active))
            .AppendStage<BsonDocument>(firstFree)
            .Match(new BsonDocument($"{Next}.0", new BsonDocument("$exists", true)))
            .Project(new BsonDocument { ["_id"] = 0, ["clinicId"] = 1, ["doctorId"] = 1, [Next] = 1 })
            .ToListAsync(cancellationToken);
        return found.ToDictionary(
            link => new Workplace(link["clinicId"].ToString()!, link["doctorId"].ToString()!),
            link => link[Next][0]["startAt"].ToUniversalTime());
    }

    public async Task<IReadOnlyList<FreeSlot>> ListAsync(
        Workplace place, DateTime now, DateTime from, DateTime before, CancellationToken cancellationToken)
    {
        var filter = Builders<SlotDocument>.Filter;
        var slots = await _slots
            .Find(
                filter.Eq(slot => slot.DoctorId, ObjectId.Parse(place.DoctorId))
                    & filter.Eq(slot => slot.ClinicId, ObjectId.Parse(place.ClinicId))
                    & filter.Gte(slot => slot.StartAt, from)
                    & filter.Lt(slot => slot.StartAt, before)
                    & IsFree(now),
                new FindOptions { MaxTime = ClinicSearch.LongestQuery })
            .SortBy(slot => slot.StartAt)
            .Limit(MostSlotsOfADay)
            .Project(slot => new { slot.Id, slot.StartAt, slot.EndAt })
            .ToListAsync(cancellationToken);
        return [.. slots.Select(slot => new FreeSlot(slot.Id.ToString(), slot.StartAt, slot.EndAt))];
    }

    // The second part says nothing new. It lets the database use the index that has only open and held slots.
    private static FilterDefinition<SlotDocument> IsFree(DateTime now) =>
        SlotFilters.FreeAt(now) & Builders<SlotDocument>.Filter.In(slot => slot.Status, Mongo.Migrations.FreeSlotIndex.Statuses);
}
