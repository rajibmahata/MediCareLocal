using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Messaging;

/// <summary>The worker side of the outbox. The unit of work writes the events, and this moves them on.</summary>
internal sealed class OutboxStore(IMongoDatabase database, TimeProvider time)
{
    /// <summary>Longer than one publish can take, so that another worker does not take the same event.</summary>
    public static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);

    private static readonly FilterDefinitionBuilder<OutboxDocument> Filter = Builders<OutboxDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<OutboxDocument> Update = Builders<OutboxDocument>.Update;

    private readonly IMongoCollection<OutboxDocument> _outbox = database.GetCollection<OutboxDocument>(OutboxDocument.Collection);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>Takes the oldest event that is due and that no other worker holds.</summary>
    public async Task<OutboxDocument?> TakeAsync(CancellationToken cancellationToken)
    {
        var now = Now;
        return await _outbox.FindOneAndUpdateAsync(
            Filter.Eq(record => record.Status, OutboxStatus.Pending)
                & Filter.Lte(record => record.NextAttemptAt, now)
                & (Filter.Eq(record => record.LeaseUntil, null) | Filter.Lte(record => record.LeaseUntil, now)),
            Update.Set(record => record.LeaseUntil, now + Lease)
                .Inc(record => record.Attempts, 1)
                .Set(record => record.UpdatedAt, now),
            new FindOneAndUpdateOptions<OutboxDocument>
            {
                Sort = Builders<OutboxDocument>.Sort.Ascending(record => record.NextAttemptAt),
                ReturnDocument = ReturnDocument.After,
            },
            cancellationToken);
    }

    /// <summary>The queue has the event.</summary>
    public Task MarkSentAsync(OutboxDocument taken, CancellationToken cancellationToken) =>
        _outbox.UpdateOneAsync(
            StillHeld(taken),
            Update.Set(record => record.Status, OutboxStatus.Sent)
                .Set(record => record.LeaseUntil, null)
                .Set(record => record.UpdatedAt, Now),
            cancellationToken: cancellationToken);

    /// <summary>The queue did not take the event. It is never given up, because the queue comes back.</summary>
    public Task ReleaseAsync(OutboxDocument taken, TimeSpan delay, CancellationToken cancellationToken) =>
        _outbox.UpdateOneAsync(
            StillHeld(taken),
            Update.Set(record => record.NextAttemptAt, Now + delay)
                .Set(record => record.LeaseUntil, null)
                .Set(record => record.UpdatedAt, Now),
            cancellationToken: cancellationToken);

    /// <summary>
    /// This copy of the event is in the dead letter queue. When the event was published again since, the newer copy
    /// decides, or an event that waits here for its SMS would never go out.
    /// </summary>
    public Task MarkFailedAsync(string eventId, int attempt, CancellationToken cancellationToken) =>
        _outbox.UpdateOneAsync(
            Filter.Eq(record => record.EventId, eventId) & Filter.Eq(record => record.Attempts, attempt),
            Update.Set(record => record.Status, OutboxStatus.Failed)
                .Set(record => record.LeaseUntil, null)
                .Set(record => record.UpdatedAt, Now),
            cancellationToken: cancellationToken);

    // Attempts goes up each time someone takes the event, so it shows who holds it.
    private static FilterDefinition<OutboxDocument> StillHeld(OutboxDocument taken) =>
        Filter.Eq(record => record.Id, taken.Id)
        & Filter.Eq(record => record.Status, OutboxStatus.Pending)
        & Filter.Eq(record => record.Attempts, taken.Attempts);
}
