using MediCareLocal.Infrastructure.Schedules;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>For the message about a schedule change, which names all sessions that were cancelled together.</summary>
internal sealed class ScheduleChangeIndex : IMigration
{
    public string Id => "2026-12-25-schedule-change-index";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken) =>
        database.GetCollection<SessionDocument>(SessionDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<SessionDocument>(
                Builders<SessionDocument>.IndexKeys.Ascending(session => session.ChangeId),
                new CreateIndexOptions<SessionDocument>
                {
                    // Most sessions are never cancelled.
                    PartialFilterExpression = Builders<SessionDocument>.Filter.Type(session => session.ChangeId, BsonType.ObjectId),
                }),
            cancellationToken: cancellationToken);
}
