using MediCareLocal.Domain;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Reviews;
using MediCareLocal.IntegrationTests.Access;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Reviews;

/// <summary>Reviews that are already there, with the totals of the doctor.</summary>
internal static class ReviewData
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<ReviewDocument> Save(
        IMongoDatabase database, TenantOwner owner, int rating = 5, string? text = "Good", DateTime? createdAt = null)
    {
        var now = createdAt ?? DateTime.UtcNow;
        var review = new ReviewDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            BookingId = ObjectId.Parse(EntityId.New()),
            PatientId = ObjectId.Parse(owner.PatientId),
            DoctorId = ObjectId.Parse(owner.DoctorId),
            ClinicId = ObjectId.Parse(owner.ClinicId),
            Rating = rating,
            Text = text,
            AuthorDisplayName = "Meena D.",
            Visible = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        await database.GetCollection<ReviewDocument>(ReviewDocument.Collection).InsertOneAsync(review, cancellationToken: Cancel);
        await database.GetCollection<DoctorDocument>(DoctorDocument.Collection).UpdateOneAsync(
            doctor => doctor.Id == review.DoctorId,
            Builders<DoctorDocument>.Update.Inc(doctor => doctor.RatingSum, rating).Inc(doctor => doctor.RatingCount, 1),
            cancellationToken: Cancel);
        return review;
    }
}
