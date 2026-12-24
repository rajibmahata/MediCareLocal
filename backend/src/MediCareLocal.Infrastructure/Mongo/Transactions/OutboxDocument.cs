using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Mongo.Transactions;

internal enum OutboxStatus
{
    Pending,
    Sent,
    Failed,
}

internal sealed class OutboxDocument
{
    public const string Collection = "outbox";

    public ObjectId Id { get; init; }

    public required string EventId { get; init; }

    public required string Type { get; init; }

    /// <summary>Ids only, no personal data.</summary>
    public required BsonDocument Payload { get; init; }

    public required OutboxStatus Status { get; init; }

    public int Attempts { get; init; }

    public required DateTime NextAttemptAt { get; init; }

    public DateTime? LeaseUntil { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
