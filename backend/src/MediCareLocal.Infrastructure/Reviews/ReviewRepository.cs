using MediCareLocal.Application.Reviews;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Reviews;
using MediCareLocal.Infrastructure.Access;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MediCareLocal.Infrastructure.Search;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Reviews;

internal sealed class ReviewRepository(IMongoDatabase database, MongoSession session, TenantFilter tenant, TimeProvider time)
    : IReviewRepository
{
    private static readonly TenantFields<ReviewDocument> Owners = new()
    {
        Patient = review => review.PatientId,
        Doctor = review => review.DoctorId,
        Clinic = review => review.ClinicId,
    };

    private static readonly FindOptions Limited = new() { MaxTime = ClinicSearch.LongestQuery };

    private static readonly FindOneAndUpdateOptions<ReviewDocument> NewReview = new() { ReturnDocument = ReturnDocument.After };

    private static readonly FindOneAndUpdateOptions<DoctorDocument, int> HidesUsedNow = new()
    {
        ReturnDocument = ReturnDocument.After,
        Projection = Builders<DoctorDocument>.Projection.Expression(doctor => doctor.HideActionsUsed),
    };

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
            .Find(session.ForRead(), review => review.PatientId == owner && review.TextRemovedAt == null)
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
                    .Set(review => review.Reply, null)
                    .Set(review => review.TextRemovedAt, Now)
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

    public async Task<Review?> SaveReplyAsync(string reviewId, ReviewReply reply, CancellationToken cancellationToken)
    {
        if (OwnReviewWith(reviewId) is not { } own)
        {
            return null;
        }

        var saved = await _reviews.FindOneAndUpdateAsync(
            session.ForWrite(),
            own & Builders<ReviewDocument>.Filter.Eq(review => review.TextRemovedAt, null),
            Builders<ReviewDocument>.Update
                .Set(review => review.Reply, new ReviewReplyDocument(reply.Text, ObjectId.Parse(reply.By), reply.At))
                .Set(review => review.UpdatedAt, reply.At),
            NewReview,
            cancellationToken);
        return saved is null ? null : ToReview(saved);
    }

    public async Task<bool> ReadIsOwnAsync(string reviewId, CancellationToken cancellationToken) =>
        OwnReviewWith(reviewId) is { } own && await _reviews.Find(own).AnyAsync(cancellationToken);

    public async Task<string?> SetVisibleAsync(string reviewId, bool visible, string by, CancellationToken cancellationToken)
    {
        if (OwnReviewWith(reviewId) is not { } own)
        {
            return null;
        }

        var now = Now;
        var changed = await _reviews.FindOneAndUpdateAsync(
            session.ForWrite(),
            own & Builders<ReviewDocument>.Filter.Eq(review => review.Visible, !visible),
            Builders<ReviewDocument>.Update
                .Set(review => review.Visible, visible)
                .Set(review => review.HiddenAt, visible ? null : now)
                .Set(review => review.HiddenBy, visible ? null : ObjectId.Parse(by))
                .Set(review => review.UpdatedAt, now),
            NewReview,
            cancellationToken);
        return changed?.DoctorId.ToString();
    }

    public async Task<int?> UseHideAsync(string doctorId, int limit, CancellationToken cancellationToken)
    {
        // The count after this update is at least 1, so 0 means that no doctor matched.
        var id = ObjectId.Parse(doctorId);
        var used = await _doctors.FindOneAndUpdateAsync(
            session.ForWrite(),
            Builders<DoctorDocument>.Filter.Where(doctor => doctor.Id == id && doctor.HideActionsUsed < limit),
            Builders<DoctorDocument>.Update
                .Inc(doctor => doctor.HideActionsUsed, 1)
                .Inc(doctor => doctor.HiddenReviewCount, 1)
                .Set(doctor => doctor.UpdatedAt, Now),
            HidesUsedNow,
            cancellationToken);
        return used == 0 ? null : used;
    }

    public Task<int> CountShownAsync(string doctorId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(doctorId);
        return _doctors.FindOneAndUpdateAsync(
            session.ForWrite(),
            Builders<DoctorDocument>.Filter.Eq(doctor => doctor.Id, id),
            Builders<DoctorDocument>.Update.Inc(doctor => doctor.HiddenReviewCount, -1).Set(doctor => doctor.UpdatedAt, Now),
            HidesUsedNow,
            cancellationToken);
    }

    public async Task<int?> ReadHidesUsedAsync(string reviewId, CancellationToken cancellationToken)
    {
        if (OwnReviewWith(reviewId) is not { } own
            || await _reviews.Find(own).FirstOrDefaultAsync(cancellationToken) is not { } review)
        {
            return null;
        }

        return await _doctors.Find(doctor => doctor.Id == review.DoctorId)
            .Project(doctor => doctor.HideActionsUsed)
            .FirstAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Review>?> ReadPublicPageAsync(
        string doctorId, string? after, int most, CancellationToken cancellationToken)
    {
        var filter = Builders<ReviewDocument>.Filter;
        var ofDoctor = filter.Eq(review => review.DoctorId, ObjectId.Parse(doctorId));
        var found = await ReadPageAsync(ofDoctor, filter.Eq(review => review.Visible, true), after, most, cancellationToken);
        return found?.ConvertAll(ToReview);
    }

    public async Task<IReadOnlyList<OwnReview>?> ReadOwnPageAsync(string? after, int most, CancellationToken cancellationToken)
    {
        var found = await ReadPageAsync(tenant.Of(Owners), Builders<ReviewDocument>.Filter.Empty, after, most, cancellationToken);
        if (found is null)
        {
            return null;
        }

        var ids = found.Select(review => review.DoctorId).Distinct();
        var doctors = (await _doctors.Find(Builders<DoctorDocument>.Filter.In(doctor => doctor.Id, ids))
            .Project(doctor => new { doctor.Id, doctor.Name, doctor.HideActionsUsed })
            .Limit(most)
            .ToListAsync(cancellationToken)).ToDictionary(doctor => doctor.Id);
        return found.ConvertAll(review =>
            new OwnReview(
                ToReview(review),
                doctors[review.DoctorId].Name,
                doctors[review.DoctorId].HideActionsUsed,
                CanReply: review.TextRemovedAt is null));
    }

    private static Review ToReview(ReviewDocument stored) => new(
        stored.Id.ToString(),
        stored.BookingId.ToString(),
        stored.PatientId.ToString(),
        stored.DoctorId.ToString(),
        stored.ClinicId.ToString(),
        stored.Rating,
        stored.Text,
        stored.AuthorDisplayName,
        stored.Visible,
        stored.CreatedAt,
        stored.Reply is { } reply ? new ReviewReply(reply.Text, reply.By.ToString(), reply.At) : null);

    /// <summary>A page of a list. The cursor is looked up in the whole list, because its review can be hidden by now.</summary>
    private async Task<List<ReviewDocument>?> ReadPageAsync(
        FilterDefinition<ReviewDocument> list,
        FilterDefinition<ReviewDocument> shown,
        string? after,
        int most,
        CancellationToken cancellationToken)
    {
        var filter = Builders<ReviewDocument>.Filter;
        var page = list & shown;
        if (!string.IsNullOrEmpty(after))
        {
            var last = ObjectId.TryParse(after, out var id)
                ? await _reviews.Find(list & filter.Eq(review => review.Id, id), Limited).FirstOrDefaultAsync(cancellationToken)
                : null;
            if (last is null)
            {
                return null;
            }

            // The id counts too, because two reviews can have the same time.
            page &= filter.Lt(review => review.CreatedAt, last.CreatedAt)
                | (filter.Eq(review => review.CreatedAt, last.CreatedAt) & filter.Lt(review => review.Id, last.Id));
        }

        return await _reviews.Find(page, Limited)
            .Sort(Builders<ReviewDocument>.Sort.Descending(review => review.CreatedAt).Descending(review => review.Id))
            .Limit(most)
            .ToListAsync(cancellationToken);
    }

    private FilterDefinition<ReviewDocument>? OwnReviewWith(string reviewId) =>
        ObjectId.TryParse(reviewId, out var id)
            ? Builders<ReviewDocument>.Filter.Eq(review => review.Id, id) & tenant.Of(Owners)
            : null;
}
