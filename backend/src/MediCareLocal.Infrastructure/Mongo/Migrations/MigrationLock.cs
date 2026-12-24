using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>
/// Lets one process migrate while the others wait. The holder renews its lease, so a lock that was
/// left behind by a crash opens again after <see cref="Lease"/>.
/// </summary>
internal sealed class MigrationLock : IAsyncDisposable
{
    public const string Collection = "migrationLocks";
    public const string LockId = "migrations";

    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RenewEvery = TimeSpan.FromSeconds(10);

    // A renewal that hangs must be given up before the lease ends.
    private static readonly TimeSpan RenewWithin = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan AskAgainAfter = TimeSpan.FromMilliseconds(500);

    private readonly IMongoCollection<BsonDocument> _locks;
    private readonly TimeProvider _time;
    private readonly string _owner = Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _released = new();
    private readonly CancellationTokenSource _lost = new();
    private Task _renewing = Task.CompletedTask;

    private MigrationLock(IMongoDatabase database, TimeProvider time)
    {
        _locks = database.GetCollection<BsonDocument>(Collection);
        _time = time;
    }

    /// <summary>Cancelled when the lease could not be renewed, because another process may start then.</summary>
    public CancellationToken Lost => _lost.Token;

    public static async Task<MigrationLock> TakeAsync(IMongoDatabase database, TimeProvider time, CancellationToken cancellationToken)
    {
        var migrationLock = new MigrationLock(database, time);
        while (!await migrationLock.TryTakeAsync(cancellationToken))
        {
            await Task.Delay(AskAgainAfter, time, cancellationToken);
        }

        migrationLock._renewing = migrationLock.RenewAsync();
        return migrationLock;
    }

    public async ValueTask DisposeAsync()
    {
        await _released.CancelAsync();
        await _renewing;
        try
        {
            await _locks.DeleteOneAsync(document => document["_id"] == LockId && document["owner"] == _owner);
        }
        catch (Exception e) when (e is MongoException or TimeoutException)
        {
            // The lease ends by itself.
        }

        _released.Dispose();
        _lost.Dispose();
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private async Task<bool> TryTakeAsync(CancellationToken cancellationToken)
    {
        try
        {
            // While another process holds the lock, nothing matches, and the insert fails on the id.
            await _locks.UpdateOneAsync(
                document => document["_id"] == LockId && document["leaseUntil"] < Now,
                Builders<BsonDocument>.Update.Set("owner", _owner).Set("leaseUntil", Now + Lease),
                new UpdateOptions { IsUpsert = true },
                cancellationToken);
            return true;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    private async Task RenewAsync()
    {
        try
        {
            while (true)
            {
                await Task.Delay(RenewEvery, _time, _released.Token);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_released.Token);
                limit.CancelAfter(RenewWithin);
                var renewed = await _locks.UpdateOneAsync(
                    document => document["_id"] == LockId && document["owner"] == _owner,
                    Builders<BsonDocument>.Update.Set("leaseUntil", Now + Lease),
                    cancellationToken: limit.Token);
                if (renewed.MatchedCount == 0)
                {
                    await _lost.CancelAsync();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (_released.IsCancellationRequested)
        {
            // The work is done.
        }
        catch (Exception e) when (e is MongoException or TimeoutException or OperationCanceledException)
        {
            await _lost.CancelAsync();
        }
    }
}
