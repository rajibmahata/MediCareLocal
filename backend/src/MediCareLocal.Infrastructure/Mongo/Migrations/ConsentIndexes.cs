using MediCareLocal.Infrastructure.Privacy;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class ConsentIndexes : IMigration
{
    public string Id => "2026-12-24-consent-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var keys = Builders<ConsentDocument>.IndexKeys;
        return database.GetCollection<ConsentDocument>(ConsentDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<ConsentDocument>(
                    keys.Ascending(consent => consent.SubjectId)
                        .Ascending(consent => consent.SubjectType)
                        .Ascending(consent => consent.Purpose)
                        .Descending(consent => consent.GrantedAt)),
                new CreateIndexModel<ConsentDocument>(
                    keys.Ascending(consent => consent.SubjectId)
                        .Ascending(consent => consent.SubjectType)
                        .Ascending(consent => consent.Purpose)
                        .Ascending(consent => consent.NoticeVersion)
                        .Ascending(consent => consent.Locale),
                    new CreateIndexOptions<ConsentDocument>
                    {
                        Unique = true,
                        PartialFilterExpression = Builders<ConsentDocument>.Filter.Eq(consent => consent.WithdrawnAt, null),
                    }),
            ],
            cancellationToken);
    }
}
