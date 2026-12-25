using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>For the free times of a doctor at a clinic. Booked and blocked slots are not in it, so a full week costs nothing.</summary>
internal sealed class FreeSlotIndex : IMigration
{
    /// <summary>A query must ask for these, or the index is not used.</summary>
    internal static readonly SlotStatus[] Statuses = [SlotStatus.Open, SlotStatus.Held];

    public string Id => "2026-12-24-free-slot-index";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken) =>
        database.GetCollection<SlotDocument>(SlotDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<SlotDocument>(
                Builders<SlotDocument>.IndexKeys
                    .Ascending(slot => slot.DoctorId).Ascending(slot => slot.ClinicId).Ascending(slot => slot.StartAt),
                new CreateIndexOptions<SlotDocument>
                {
                    PartialFilterExpression = Builders<SlotDocument>.Filter.In(slot => slot.Status, Statuses),
                }),
            cancellationToken: cancellationToken);
}
