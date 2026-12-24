using MediCareLocal.Infrastructure.Auth;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class StaffLoginIndexes : IMigration
{
    public string Id => "2026-12-24-staff-login-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var staff = Builders<StaffUserDocument>.IndexKeys;
        await database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<StaffUserDocument>(staff.Ascending(user => user.Email), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<StaffUserDocument>(staff.Ascending(user => user.Role)),
            ],
            cancellationToken);

        var links = Builders<StaffLinkDocument>.IndexKeys;
        await database.GetCollection<StaffLinkDocument>(StaffLinkDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<StaffLinkDocument>(links.Ascending(link => link.StaffUserId)),
                new CreateIndexModel<StaffLinkDocument>(
                    links.Ascending(link => link.ExpiresAt), new CreateIndexOptions { ExpireAfter = TimeSpan.Zero }),
            ],
            cancellationToken);
    }
}
