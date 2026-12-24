using System.Linq.Expressions;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Privacy;

internal sealed class ConsentRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IConsentRepository
{
    // The unique index allows one for each purpose, notice and language, so this is never reached.
    private const int MostGranted = 500;

    private readonly IMongoCollection<ConsentDocument> _consents = database.GetCollection<ConsentDocument>(ConsentDocument.Collection);

    public async Task<IReadOnlyList<Consent>> FindGrantedAsync(
        ConsentSubject subjectType, string subjectId, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(subjectId);
        var found = await _consents
            .Find(session.ForRead(), consent => consent.SubjectId == id && consent.SubjectType == subjectType && consent.WithdrawnAt == null)
            .Limit(MostGranted)
            .ToListAsync(cancellationToken);
        return [.. found.Select(consent => consent.ToConsent())];
    }

    public async Task<Consent?> FindLatestAsync(
        ConsentSubject subjectType, string subjectId, string purpose, CancellationToken cancellationToken)
    {
        var found = await _consents
            .Find(session.ForRead(), ConsentDocument.Of(subjectType, subjectId, purpose))
            .SortByDescending(consent => consent.GrantedAt)
            .Limit(1)
            .ToListAsync(cancellationToken);
        return found.Count == 0 ? null : found[0].ToConsent();
    }

    public Task AddAsync(Consent consent, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return _consents.InsertOneAsync(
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
                WithdrawnAt = consent.WithdrawnAt,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public Task SaveAsync(Consent consent, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(consent.Id);
        return _consents.UpdateOneAsync(
            session.ForWrite(),
            document => document.Id == id,
            Builders<ConsentDocument>.Update
                .Set(document => document.WithdrawnAt, consent.WithdrawnAt)
                .Set(document => document.UpdatedAt, time.GetUtcNow().UtcDateTime),
            cancellationToken: cancellationToken);
    }
}

internal sealed class ConsentLookup(IMongoDatabase database) : IConsentLookup
{
    private readonly IMongoCollection<ConsentDocument> _consents = database.GetCollection<ConsentDocument>(ConsentDocument.Collection);

    public async Task<bool> IsGrantedAsync(
        ConsentSubject subjectType, string subjectId, string purpose, CancellationToken cancellationToken) =>
        await _consents
            .Find(Builders<ConsentDocument>.Filter.And(
                ConsentDocument.Of(subjectType, subjectId, purpose),
                Builders<ConsentDocument>.Filter.Eq(consent => consent.WithdrawnAt, null)))
            .Limit(1)
            .AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<Consent>> ListLatestAsync(
        ConsentSubject subjectType, string subjectId, CancellationToken cancellationToken)
    {
        var latest = new List<Consent>();
        foreach (var purpose in ConsentPurposes.Of(subjectType))
        {
            var found = await _consents
                .Find(ConsentDocument.Of(subjectType, subjectId, purpose))
                .SortByDescending(consent => consent.GrantedAt)
                .Limit(1)
                .ToListAsync(cancellationToken);
            latest.AddRange(found.Select(consent => consent.ToConsent()));
        }

        return latest;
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

    public static FilterDefinition<ConsentDocument> Of(ConsentSubject subjectType, string subjectId, string purpose)
    {
        var id = ObjectId.Parse(subjectId);
        Expression<Func<ConsentDocument, bool>> filter =
            consent => consent.SubjectId == id && consent.SubjectType == subjectType && consent.Purpose == purpose;
        return filter;
    }

    public Consent ToConsent() =>
        new(Id.ToString(), SubjectType, SubjectId.ToString(), Purpose, NoticeVersion, Locale, GrantedAt, WithdrawnAt);
}
