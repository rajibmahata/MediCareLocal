using MediCareLocal.Infrastructure.Search;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class PinCodeIndexes : IMigration
{
    public string Id => "2026-12-24-pin-code-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var keys = Builders<PinCodeDocument>.IndexKeys;
        return database.GetCollection<PinCodeDocument>(PinCodeDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<PinCodeDocument>(
                    keys.Ascending(area => area.PinCode).Ascending(area => area.Area).Ascending(area => area.District),
                    new CreateIndexOptions { Unique = true }),

                // Names of places are not English words, so no word endings or stop words are removed.
                new CreateIndexModel<PinCodeDocument>(
                    keys.Text(area => area.Area).Text(area => area.District),
                    new CreateIndexOptions { DefaultLanguage = "none" }),
            ],
            cancellationToken);
    }
}
