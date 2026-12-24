using MediCareLocal.Application.Transactions;
using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Mongo.Transactions;

internal sealed class AuditLogDocument
{
    public const string Collection = "auditLogs";

    public ObjectId Id { get; init; }

    public required ActorType ActorType { get; init; }

    public required BsonValue? ActorId { get; init; }

    public required string Action { get; init; }

    public required string EntityType { get; init; }

    public required BsonValue EntityId { get; init; }

    public required IReadOnlyList<string> ChangedFields { get; init; }

    public required string TraceId { get; init; }

    public required DateTime At { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
