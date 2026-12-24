using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Privacy;

internal sealed class DataRequestRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : IDataRequestRepository
{
    public Task AddAsync(DataRequest request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return database.GetCollection<DataRequestDocument>(DataRequestDocument.Collection).InsertOneAsync(
            session.ForWrite(),
            new DataRequestDocument
            {
                Id = ObjectId.Parse(request.Id),
                SubjectType = request.SubjectType,
                SubjectId = ObjectId.Parse(request.SubjectId),
                Type = request.Type,
                Status = request.Status,
                DueAt = request.DueAt,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }
}

internal sealed class DataRequestDocument
{
    public const string Collection = "dataRequests";

    public ObjectId Id { get; init; }

    public required ConsentSubject SubjectType { get; init; }

    public required ObjectId SubjectId { get; init; }

    public required DataRequestType Type { get; init; }

    public required DataRequestStatus Status { get; init; }

    public required DateTime DueAt { get; init; }

    public DateTime? CompletedAt { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
