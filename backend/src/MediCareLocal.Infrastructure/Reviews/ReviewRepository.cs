using MediCareLocal.Application.Reviews;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Reviews;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Reviews;

internal sealed class ReviewRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IReviewRepository
{
    private readonly IMongoCollection<ReviewDocument> _reviews = database.GetCollection<ReviewDocument>(ReviewDocument.Collection);

    private readonly IMongoCollection<DoctorDocument> _doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public Task<bool> IsReviewedAsync(string bookingId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(bookingId);
        return _reviews.Find(session.ForRead(), review => review.BookingId == id).AnyAsync(cancellationToken);
    }

    public Task<bool> ReadIsReviewedAsync(string bookingId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(bookingId);
        return _reviews.Find(review => review.BookingId == id).AnyAsync(cancellationToken);
    }

    public Task AddAsync(Review review, CancellationToken cancellationToken) =>
        _reviews.InsertOneAsync(
            session.ForWrite(),
            new ReviewDocument
            {
                Id = ObjectId.Parse(review.Id),
                BookingId = ObjectId.Parse(review.BookingId),
                PatientId = ObjectId.Parse(review.PatientId),
                DoctorId = ObjectId.Parse(review.DoctorId),
                ClinicId = ObjectId.Parse(review.ClinicId),
                Rating = review.Rating,
                Text = review.Text,
                AuthorDisplayName = review.AuthorDisplayName,
                Visible = review.Visible,
                CreatedAt = review.CreatedAt,
                UpdatedAt = review.CreatedAt,
            },
            cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<string>> RemoveTextsAsync(string patientId, CancellationToken cancellationToken)
    {
        // No limit: a text that is left out would stay public.
        var owner = ObjectId.Parse(patientId);
        var ids = await _reviews
            .Find(session.ForRead(), review => review.PatientId == owner && (review.Text != null || review.AuthorDisplayName != null))
            .Project(review => review.Id)
            .ToListAsync(cancellationToken);
        if (ids.Count > 0)
        {
            await _reviews.UpdateManyAsync(
                session.ForWrite(),
                Builders<ReviewDocument>.Filter.In(review => review.Id, ids),
                Builders<ReviewDocument>.Update
                    .Set(review => review.Text, null)
                    .Set(review => review.AuthorDisplayName, null)
                    .Set(review => review.UpdatedAt, Now),
                cancellationToken: cancellationToken);
        }

        return [.. ids.Select(id => id.ToString())];
    }

    public async Task<DoctorRating> AddRatingAsync(string doctorId, int rating, CancellationToken cancellationToken)
    {
        // The change locks the doctor for other reviews until the transaction ends.
        var id = ObjectId.Parse(doctorId);
        var doctor = await _doctors.FindOneAndUpdateAsync<DoctorDocument>(
            session.ForWrite(),
            stored => stored.Id == id,
            Builders<DoctorDocument>.Update.Inc(stored => stored.RatingSum, rating).Inc(stored => stored.RatingCount, 1),
            new FindOneAndUpdateOptions<DoctorDocument> { ReturnDocument = ReturnDocument.After },
            cancellationToken);
        return new DoctorRating(doctor.RatingSum, doctor.RatingCount);
    }
}
