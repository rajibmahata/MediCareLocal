using MediCareLocal.Infrastructure.Reviews;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>For the lists of the doctor and the clinic, which also have hidden reviews.</summary>
internal sealed class OwnReviewIndexes : IMigration
{
    public string Id => "2026-12-25-review-own-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var reviews = Builders<ReviewDocument>.IndexKeys;
        return database.GetCollection<ReviewDocument>(ReviewDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<ReviewDocument>(
                    reviews.Ascending(review => review.DoctorId).Descending(review => review.CreatedAt).Descending(review => review.Id)),
                new CreateIndexModel<ReviewDocument>(
                    reviews.Ascending(review => review.ClinicId).Descending(review => review.CreatedAt).Descending(review => review.Id)),
            ],
            cancellationToken);
    }
}
