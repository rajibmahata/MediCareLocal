using MediCareLocal.Infrastructure.Notifications;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>Fake messages hold phone numbers and login codes, so they do not stay.</summary>
internal sealed class FakeMessageExpiry : IMigration
{
    public string Id => "2026-12-24-fake-message-expiry";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken) =>
        database.GetCollection<FakeMessageDocument>(FakeMessageDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<FakeMessageDocument>(
                Builders<FakeMessageDocument>.IndexKeys.Ascending(message => message.CreatedAt),
                new CreateIndexOptions { ExpireAfter = TimeSpan.FromDays(1) }),
            cancellationToken: cancellationToken);
}
