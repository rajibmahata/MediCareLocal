using MediCareLocal.Infrastructure.Auth;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class RefreshTokenIndexes : IMigration
{
    public string Id => "2026-12-24-refresh-token-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var tokens = Builders<RefreshTokenDocument>.IndexKeys;
        return database.GetCollection<RefreshTokenDocument>(RefreshTokenDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<RefreshTokenDocument>(tokens.Ascending(token => token.TokenHash), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<RefreshTokenDocument>(tokens.Ascending(token => token.FamilyId)),
                new CreateIndexModel<RefreshTokenDocument>(tokens.Ascending(token => token.UserId)),
                new CreateIndexModel<RefreshTokenDocument>(
                    tokens.Ascending(token => token.ExpiresAt), new CreateIndexOptions { ExpireAfter = TimeSpan.Zero }),
            ],
            cancellationToken);
    }
}
