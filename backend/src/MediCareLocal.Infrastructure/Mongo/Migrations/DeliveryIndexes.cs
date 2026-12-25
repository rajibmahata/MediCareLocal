using MediCareLocal.Infrastructure.Notifications;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>Finds a message by the id of the provider, and WhatsApp messages that have not arrived.</summary>
internal sealed class DeliveryIndexes : IMigration
{
    public string Id => "2026-12-24-notification-delivery-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var keys = Builders<NotificationDocument>.IndexKeys;
        return database.GetCollection<NotificationDocument>(NotificationDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<NotificationDocument>(keys.Ascending(record => record.ProviderMessageId)),
                new CreateIndexModel<NotificationDocument>(keys.Ascending(record => record.FallbackAt)),
            ],
            cancellationToken);
    }
}
