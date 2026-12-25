using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Notifications;

/// <summary>
/// The provider can report before the worker has saved the id of the message. Such a report is lost, and then an SMS
/// may follow a WhatsApp message that did arrive. That is better than no message.
/// </summary>
internal sealed class MongoDeliveryReports(IMongoDatabase database, MongoSession session, IUnitOfWork unitOfWork, TimeProvider time)
    : IDeliveryReports
{
    private const string NotDelivered = "NOT_DELIVERED";
    private const int AtOnce = 100;

    private static readonly FilterDefinitionBuilder<NotificationDocument> Filter = Builders<NotificationDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<NotificationDocument> Update = Builders<NotificationDocument>.Update;

    private readonly IMongoCollection<NotificationDocument> _records =
        database.GetCollection<NotificationDocument>(NotificationDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task SaveAsync(DeliveryReport report, CancellationToken cancellationToken)
    {
        var id = await _records.Find(Filter.Eq(record => record.ProviderMessageId, report.MessageId))
            .Project(record => (ObjectId?)record.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (id is { } known)
        {
            await (report.Arrived ? ArrivedAsync(known, cancellationToken) : GiveUpAsync(known, cancellationToken));
        }
    }

    public async Task<int> FallBackAsync(CancellationToken cancellationToken)
    {
        var count = 0;
        List<ObjectId> late;
        do
        {
            late = await _records.Find(Filter.Lte(record => record.FallbackAt, Now))
                .SortBy(record => record.FallbackAt)
                .Limit(AtOnce)
                .Project(record => record.Id)
                .ToListAsync(cancellationToken);
            foreach (var id in late)
            {
                count += await GiveUpAsync(id, cancellationToken) ? 1 : 0;
            }
        }
        while (late.Count == AtOnce);

        return count;
    }

    // Also when we had given up on it. If the SMS has not gone out yet, it is not needed any more.
    private Task<bool> ArrivedAsync(ObjectId id, CancellationToken cancellationToken) =>
        ChangeAsync(
            id,
            "MESSAGE_DELIVERED",
            record => record.Status is NotificationStatus.Sent or NotificationStatus.Failed,
            _ => Update.Set(record => record.Status, NotificationStatus.Delivered),
            cancellationToken);

    /// <summary>False when the message arrived in the meantime, or someone else was first.</summary>
    private Task<bool> GiveUpAsync(ObjectId id, CancellationToken cancellationToken) =>
        ChangeAsync(
            id,
            "MESSAGE_NOT_DELIVERED",
            record => record.Status == NotificationStatus.Sent,
            found => Update.Set(record => record.Status, NotificationStatus.Failed)
                .Set(record => record.Attempts.ElementAt(found.Attempts.Count - 1).Error, NotDelivered),
            cancellationToken);

    private async Task<bool> ChangeAsync(
        ObjectId id,
        string action,
        Func<NotificationDocument, bool> isAllowed,
        Func<NotificationDocument, UpdateDefinition<NotificationDocument>> change,
        CancellationToken cancellationToken)
    {
        // A change by someone else since the read makes this run again. A crash cannot lose the SMS, because the
        // event goes back together with the change.
        var changed = await unitOfWork.RunAsync<Result<bool>>(
            async (transaction, cancel) =>
            {
                var found = await _records.Find(session.ForRead(), Filter.Eq(record => record.Id, id)).SingleOrDefaultAsync(cancel);
                if (found is null || !isAllowed(found))
                {
                    return false;
                }

                var now = Now;
                var update = change(found).Set(record => record.FallbackAt, null).Set(record => record.UpdatedAt, now);
                var updated = await _records.FindOneAndUpdateAsync(
                    session.ForWrite(),
                    Filter.Eq(record => record.Id, id),
                    update,
                    new FindOneAndUpdateOptions<NotificationDocument> { ReturnDocument = ReturnDocument.After },
                    cancel);
                if (updated is { Channel: NotificationChannel.Whatsapp, Status: NotificationStatus.Failed })
                {
                    await PutBackAsync(found.EventId, now, cancel);
                }

                transaction.Audit(new AuditEntry(action, "notification", id.ToString(), "status", "fallbackAt"));
                return true;
            },
            cancellationToken);
        return changed.Value;
    }

    // Attempts goes up as when someone takes the event, so whoever had it before cannot mark it as sent or failed.
    private Task<UpdateResult> PutBackAsync(string eventId, DateTime now, CancellationToken cancellationToken) =>
        database.GetCollection<OutboxDocument>(OutboxDocument.Collection).UpdateOneAsync(
            session.ForWrite(),
            Builders<OutboxDocument>.Filter.Eq(record => record.EventId, eventId),
            Builders<OutboxDocument>.Update.Set(record => record.Status, OutboxStatus.Pending)
                .Inc(record => record.Attempts, 1)
                .Set(record => record.NextAttemptAt, now)
                .Set(record => record.LeaseUntil, null)
                .Set(record => record.UpdatedAt, now),
            cancellationToken: cancellationToken);
}
