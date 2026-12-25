using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Transactions;

internal sealed class MongoUnitOfWork(IMongoDatabase database, MongoSession session, ICaller caller, TimeProvider time)
    : IUnitOfWork
{
    private static readonly TransactionOptions Options = new(ReadConcern.Snapshot, ReadPreference.Primary, WriteConcern.WMajority);

    public async Task<TResult> RunAsync<TResult>(
        Func<ITransaction, CancellationToken, Task<TResult>> work, CancellationToken cancellationToken)
        where TResult : Result
    {
        if (session.IsActive)
        {
            throw new InvalidOperationException("A unit of work is already running. Pass its transaction on instead.");
        }

        using var handle = await database.Client.StartSessionAsync(cancellationToken: cancellationToken);
        try
        {
            // The driver starts again when the transaction collides with another one.
            return await handle.WithTransactionAsync(
                (_, cancel) => AttemptAsync(handle, work, cancel), Options, cancellationToken);
        }
        finally
        {
            session.End();
        }
    }

    private async Task<TResult> AttemptAsync<TResult>(
        IClientSessionHandle handle, Func<ITransaction, CancellationToken, Task<TResult>> work, CancellationToken cancellationToken)
        where TResult : Result
    {
        // Records of an earlier attempt are left behind with its transaction.
        session.Begin(handle);
        var transaction = new Transaction();
        var result = await work(transaction, cancellationToken);
        if (!result.IsSuccess)
        {
            await handle.AbortTransactionAsync(cancellationToken);
            return result;
        }

        if (transaction.Entries.Count == 0 && (session.HasWritten || transaction.Events.Count + transaction.TakenBack.Count > 0))
        {
            throw new InvalidOperationException("Every write is audited. Call Audit in the unit of work.");
        }

        await SaveRecordsAsync(handle, transaction, cancellationToken);
        return result;
    }

    private async Task SaveRecordsAsync(IClientSessionHandle handle, Transaction transaction, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (transaction.Entries.Count > 0)
        {
            var actor = caller.Actor;
            await database.GetCollection<AuditLogDocument>(AuditLogDocument.Collection).InsertManyAsync(
                handle,
                transaction.Entries.Select(entry => new AuditLogDocument
                {
                    ActorType = actor.Type,
                    ActorId = actor.Id is null ? null : BsonId.From(actor.Id),
                    Action = entry.Action,
                    EntityType = entry.EntityType,
                    EntityId = BsonId.From(entry.EntityId),
                    ChangedFields = entry.ChangedFields,
                    TraceId = caller.TraceId,
                    At = now,
                    CreatedAt = now,
                    UpdatedAt = now,
                }),
                cancellationToken: cancellationToken);
        }

        foreach (var takenBack in transaction.TakenBack)
        {
            var (type, payload, notBefore) = (takenBack.Type, PayloadOf(takenBack), takenBack.NotBefore);
            await database.GetCollection<OutboxDocument>(OutboxDocument.Collection).DeleteManyAsync(
                handle,
                stored => stored.Status == OutboxStatus.Pending && stored.NextAttemptAt == notBefore && stored.Type == type && stored.Payload == payload,
                cancellationToken: cancellationToken);
        }

        if (transaction.Events.Count > 0)
        {
            await database.GetCollection<OutboxDocument>(OutboxDocument.Collection).InsertManyAsync(
                handle,
                transaction.Events.Select(outboxEvent => new OutboxDocument
                {
                    EventId = Guid.CreateVersion7(time.GetUtcNow()).ToString(),
                    Type = outboxEvent.Type,
                    Payload = PayloadOf(outboxEvent),
                    Status = OutboxStatus.Pending,
                    NextAttemptAt = outboxEvent.NotBefore ?? now,
                    CreatedAt = now,
                    UpdatedAt = now,
                }),
                cancellationToken: cancellationToken);
        }
    }

    private static BsonDocument PayloadOf(OutboxEvent outboxEvent) =>
        new(outboxEvent.Ids.Select(id => new BsonElement(id.Key, BsonId.From(id.Value))));

    private sealed class Transaction : ITransaction
    {
        public List<AuditEntry> Entries { get; } = [];

        public List<OutboxEvent> Events { get; } = [];

        public List<OutboxEvent> TakenBack { get; } = [];

        public void Audit(AuditEntry entry) => Entries.Add(entry);

        public void Publish(OutboxEvent outboxEvent) => Events.Add(outboxEvent);

        public void TakeBack(OutboxEvent outboxEvent) => TakenBack.Add(outboxEvent);
    }
}
