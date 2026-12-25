using MediCareLocal.Infrastructure.Reviews;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class ReviewIndexes : IMigration
{
    public string Id => "2026-12-25-review-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var reviews = Builders<ReviewDocument>.IndexKeys;
        return database.GetCollection<ReviewDocument>(ReviewDocument.Collection).Indexes.CreateManyAsync(
            [
                // A second check of BR-6. The first one is in the use case.
                new CreateIndexModel<ReviewDocument>(
                    reviews.Ascending(review => review.BookingId), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<ReviewDocument>(
                    reviews.Ascending(review => review.DoctorId)
                        .Ascending(review => review.Visible)
                        .Descending(review => review.CreatedAt)
                        .Descending(review => review.Id)),
                new CreateIndexModel<ReviewDocument>(reviews.Ascending(review => review.PatientId)),
            ],
            cancellationToken);
    }
}
