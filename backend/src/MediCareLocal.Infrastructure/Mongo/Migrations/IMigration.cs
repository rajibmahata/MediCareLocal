using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>
/// One step that prepares the database, such as creating indexes. Every migration in this project
/// is found by itself. Never change one that has been released: add a new one.
/// </summary>
public interface IMigration
{
    /// <summary>
    /// The date and a short name, such as <c>2026-12-24-audit-and-outbox-indexes</c>.
    /// Migrations run in the order of their ids.
    /// </summary>
    string Id { get; }

    /// <summary>Must be safe to run again, because the process can stop before the step is recorded.</summary>
    Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken);
}
