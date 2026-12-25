using MediCareLocal.Infrastructure.Bookings;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class HoldIndexes : IMigration
{
    public string Id => "2026-12-24-hold-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var owners = Builders<HoldOwnerDocument>.IndexKeys;
        await database.GetCollection<HoldOwnerDocument>(HoldOwnerDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<HoldOwnerDocument>(owners.Ascending(owner => owner.HoldTokenHash)),
                new CreateIndexModel<HoldOwnerDocument>(
                    owners.Ascending(owner => owner.ExpiresAt), new CreateIndexOptions { ExpireAfter = TimeSpan.Zero }),
            ],
            cancellationToken);
    }
}
