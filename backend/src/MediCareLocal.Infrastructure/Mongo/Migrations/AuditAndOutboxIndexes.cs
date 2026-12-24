using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class AuditAndOutboxIndexes : IMigration
{
    public string Id => "2026-12-24-audit-and-outbox-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var audit = Builders<AuditLogDocument>.IndexKeys;
        await database.GetCollection<AuditLogDocument>(AuditLogDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<AuditLogDocument>(
                audit.Ascending(log => log.EntityType).Ascending(log => log.EntityId).Descending(log => log.At)),
            cancellationToken: cancellationToken);

        var outbox = Builders<OutboxDocument>.IndexKeys;
        await database.GetCollection<OutboxDocument>(OutboxDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<OutboxDocument>(
                outbox.Ascending(record => record.Status).Ascending(record => record.NextAttemptAt)),
            cancellationToken: cancellationToken);
    }
}
