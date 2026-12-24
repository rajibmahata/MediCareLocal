using MediCareLocal.Infrastructure.Search;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>For names that start with what a person types. The text index finds whole words only.</summary>
internal sealed class AreaNameIndex : IMigration
{
    public string Id => "2026-12-24-area-name-index";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken) =>
        database.GetCollection<PinCodeDocument>(PinCodeDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<PinCodeDocument>(
                Builders<PinCodeDocument>.IndexKeys.Ascending(area => area.Area).Ascending(area => area.PinCode),
                new CreateIndexOptions { Collation = AreaDirectory.NameOrder }),
            cancellationToken: cancellationToken);
}
