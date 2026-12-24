using MediCareLocal.Infrastructure.Notifications;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>One message for each event, person and channel.</summary>
internal sealed class NotificationIndexes : IMigration
{
    public string Id => "2026-12-24-notification-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var keys = Builders<NotificationDocument>.IndexKeys;
        return database.GetCollection<NotificationDocument>(NotificationDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<NotificationDocument>(
                keys.Ascending(record => record.EventId).Ascending(record => record.RecipientId).Ascending(record => record.Channel),
                new CreateIndexOptions { Unique = true }),
            cancellationToken: cancellationToken);
    }
}
