using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Privacy;

internal sealed class ConsentRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IConsentRepository
{
    public Task AddAsync(Consent consent, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return database.GetCollection<ConsentDocument>(ConsentDocument.Collection).InsertOneAsync(
            session.ForWrite(),
            new ConsentDocument
            {
                Id = ObjectId.Parse(consent.Id),
                SubjectType = consent.SubjectType,
                SubjectId = ObjectId.Parse(consent.SubjectId),
                Purpose = consent.Purpose,
                NoticeVersion = consent.NoticeVersion,
                Locale = consent.Locale,
                GrantedAt = consent.GrantedAt,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }
}

internal sealed class ConsentDocument
{
    public const string Collection = "consents";

    public ObjectId Id { get; init; }

    public required ConsentSubject SubjectType { get; init; }

    public required ObjectId SubjectId { get; init; }

    public required string Purpose { get; init; }

    public required string NoticeVersion { get; init; }

    public required Locale Locale { get; init; }

    public required DateTime GrantedAt { get; init; }

    public DateTime? WithdrawnAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
