using MediCareLocal.Infrastructure.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>
/// Runs the migrations that are not recorded yet, before the process takes any work. Without its
/// unique indexes the database cannot stop double bookings, so a failure stops the process.
/// </summary>
internal sealed partial class MigrationRunner(
    IMongoDatabase database, IEnumerable<IMigration> migrations, TimeProvider time, ILogger<MigrationRunner> logger)
    : IHostedService
{
    public const string Collection = "migrations";

    private readonly IMigration[] _migrations = [.. migrations.OrderBy(migration => migration.Id, StringComparer.Ordinal)];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_migrations.CountBy(migration => migration.Id).FirstOrDefault(id => id.Value > 1).Key is { } twice)
        {
            throw new InvalidOperationException($"Two migrations have the id {twice}.");
        }

        await using var migrationLock = await MigrationLock.TakeAsync(database, time, cancellationToken);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, migrationLock.Lost);

        try
        {
            await RunMissingAsync(stop.Token);
        }
        catch (OperationCanceledException) when (migrationLock.Lost.IsCancellationRequested)
        {
            throw new InvalidOperationException("The migration lock was lost, so the migrations were stopped. Start again.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task RunMissingAsync(CancellationToken cancellationToken)
    {
        var records = database.GetCollection<BsonDocument>(Collection);
        var done = (await records.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(cancellationToken))
            .Select(record => record["_id"].AsString).ToHashSet();
        foreach (var migration in _migrations.Where(migration => !done.Contains(migration.Id)))
        {
            await RunAsync(migration, records, cancellationToken);
        }
    }

    private async Task RunAsync(IMigration migration, IMongoCollection<BsonDocument> records, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        try
        {
            await migration.RunAsync(database, cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            LogFailed(e, migration.Id);

            // The runtime prints this one without the log filter, and the text of MongoDB can hold
            // stored values. So the original error is only in the log.
            throw new InvalidOperationException($"Migration {migration.Id} failed: {PersonalData.RemoveFrom(e.Message)}");
        }

        var elapsed = time.GetElapsedTime(started).TotalMilliseconds;
        var now = time.GetUtcNow().UtcDateTime;
        await records.InsertOneAsync(
            new BsonDocument
            {
                ["_id"] = migration.Id,
                ["createdAt"] = now,
                ["updatedAt"] = now,
                ["schemaVersion"] = 1,
            },
            cancellationToken: cancellationToken);
        LogDone(migration.Id, elapsed);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migration {MigrationId} done in {ElapsedMs:0} ms")]
    private partial void LogDone(string migrationId, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Error, Message = "Migration {MigrationId} failed")]
    private partial void LogFailed(Exception exception, string migrationId);
}
