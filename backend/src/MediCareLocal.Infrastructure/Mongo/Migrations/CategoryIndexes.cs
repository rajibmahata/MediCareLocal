using MediCareLocal.Infrastructure.Doctors;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class CategoryIndexes : IMigration
{
    public string Id => "2026-12-24-category-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        await database.GetCollection<CategoryDocument>(CategoryDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<CategoryDocument>(Builders<CategoryDocument>.IndexKeys.Ascending(category => category.ParentId)),
            cancellationToken: cancellationToken);

        // Finds the doctors of a category, best first. Deleting a category uses it too.
        await database.GetCollection<BsonDocument>(CategoryRepository.Doctors).Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys
                .Ascending(CategoryRepository.DoctorCategoryId)
                .Ascending("verificationStatus")
                .Descending("rankScore")),
            cancellationToken: cancellationToken);
    }
}
