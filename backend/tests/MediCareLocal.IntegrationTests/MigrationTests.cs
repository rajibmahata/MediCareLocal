using MediCareLocal.Infrastructure.Mongo.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests;

public sealed class MigrationTests(SharedDependencies shared) : IAsyncLifetime
{
    private readonly TestDatabase _database = new(shared);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Start_CreatesTheIndexesOfAuditAndOutbox()
    {
        await using var scope = _database.NewScope();
        await scope.ServiceProvider.GetServices<IHostedService>().OfType<MigrationRunner>().Single().StartAsync(Cancel);

        Assert.Contains("entityType_1_entityId_1_at_-1", await IndexNames("auditLogs"));
        Assert.Contains("status_1_nextAttemptAt_1", await IndexNames("outbox"));
        Assert.Contains("status_1_serviceDate_1", await IndexNames("bookings"));
        Assert.Contains("2026-12-24-audit-and-outbox-indexes", await RecordedIds());
        Assert.Empty(await _database.All(MigrationLock.Collection));
    }

    /// <summary>The other tests are root in MongoDB. The real app only has the role of infra/mongo/init-user.js.</summary>
    [Fact]
    public async Task Start_WithTheRightsOfTheRealApp_RunsEveryMigration()
    {
        const string name = "app";
        const string password = "only-for-this-test";
        var database = _database.Mongo.DatabaseNamespace.DatabaseName;
        await _database.Mongo.RunCommandAsync<BsonDocument>(
            new BsonDocument
            {
                ["createUser"] = name,
                ["pwd"] = password,
                ["roles"] = new BsonArray { new BsonDocument { ["role"] = "readWrite", ["db"] = database } },
            },
            cancellationToken: Cancel);
        try
        {
            var address = new MongoUrlBuilder(shared.Settings["Mongo:ConnectionString"])
            {
                Username = name,
                Password = password,
                AuthenticationSource = database,
            };
            using var client = new MongoClient(address.ToMongoUrl());
            await using var scope = _database.NewScope();
            var migrations = scope.ServiceProvider.GetServices<IMigration>().ToList();

            await new MigrationRunner(client.GetDatabase(database), migrations, TimeProvider.System, NullLogger<MigrationRunner>.Instance)
                .StartAsync(Cancel);

            Assert.Equal(migrations.Count, (await RecordedIds()).Count);
        }
        finally
        {
            await _database.Mongo.RunCommandAsync<BsonDocument>(new BsonDocument("dropUser", name), cancellationToken: Cancel);
        }
    }

    [Fact]
    public async Task Start_OfSeveralProcessesAtOnce_RunsEachMigrationOnceAndInOrder()
    {
        var ran = new List<string>();
        IMigration[] migrations = [new Probe("2027-02", ran), new Probe("2027-01", ran)];

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Runner(migrations).StartAsync(Cancel)));
        await Runner([.. migrations, new Probe("2026-12", ran)]).StartAsync(Cancel);

        Assert.Equal(["2027-01", "2027-02", "2026-12"], ran);
        Assert.Equal(["2026-12", "2027-01", "2027-02"], await RecordedIds());
    }

    [Fact]
    public async Task Start_WhenAMigrationFails_StopsAndRunsItAgainNextTime()
    {
        var ran = new List<string>();
        var broken = new Probe("2027-01", ran) { Error = "dup key: { phone: \"+919876543210\" }" };
        var next = new Probe("2027-02", ran);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Runner([broken, next]).StartAsync(Cancel));

        Assert.Contains("2027-01", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("9876543210", error.ToString(), StringComparison.Ordinal);
        Assert.Empty(await RecordedIds());

        broken.Error = null;
        await Runner([broken, next]).StartAsync(Cancel);
        Assert.Equal(["2027-01", "2027-01", "2027-02"], ran);
    }

    [Fact]
    public async Task Start_WhenAProcessCrashedWithTheLock_TakesItWhenTheLeaseEnds()
    {
        await _database.Collection(MigrationLock.Collection).InsertOneAsync(
            new BsonDocument { ["_id"] = MigrationLock.LockId, ["owner"] = "gone", ["leaseUntil"] = DateTime.UtcNow.AddSeconds(2) },
            cancellationToken: Cancel);
        var ran = new List<string>();

        var start = Runner([new Probe("2027-01", ran)]).StartAsync(Cancel);
        await Task.Delay(TimeSpan.FromSeconds(1), Cancel);
        Assert.Empty(ran);

        await start;
        Assert.Equal(["2027-01"], ran);
    }

    [Fact]
    public async Task Start_WhenAnotherProcessTakesTheLock_StopsTheMigration()
    {
        var stolen = new Probe("2027-01", [])
        {
            Work = async cancel =>
            {
                await _database.Collection(MigrationLock.Collection).UpdateOneAsync(
                    document => document["_id"] == MigrationLock.LockId, Builders<BsonDocument>.Update.Set("owner", "other"), cancellationToken: cancel);
                await Task.Delay(TimeSpan.FromSeconds(30), cancel);
            },
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Runner([stolen]).StartAsync(Cancel));

        Assert.Contains("lock was lost", error.Message, StringComparison.Ordinal);
        Assert.Empty(await RecordedIds());
        Assert.Equal("other", Assert.Single(await _database.All(MigrationLock.Collection))["owner"].AsString);
    }

    [Fact]
    public async Task Start_WithTwoMigrationsOfOneId_IsRefused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Runner([new Probe("2027-01", []), new Probe("2027-01", [])]).StartAsync(Cancel));
    }

    private MigrationRunner Runner(IMigration[] migrations) =>
        new(_database.Mongo, migrations, TimeProvider.System, NullLogger<MigrationRunner>.Instance);

    private async Task<List<string>> RecordedIds() =>
        [.. (await _database.All(MigrationRunner.Collection)).Select(record => record["_id"].AsString).Order(StringComparer.Ordinal)];

    private async Task<List<string>> IndexNames(string collection)
    {
        using var indexes = await _database.Collection(collection).Indexes.ListAsync(Cancel);
        return [.. (await indexes.ToListAsync(Cancel)).Select(index => index["name"].AsString)];
    }

    private sealed class Probe(string id, List<string> ran) : IMigration
    {
        public string? Error { get; set; }

        public Func<CancellationToken, Task> Work { get; init; } = cancel => Task.Delay(50, cancel);

        public string Id => id;

        public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
        {
            ran.Add(id);
            await Work(cancellationToken);
            if (Error is not null)
            {
                throw new InvalidOperationException(Error);
            }
        }
    }
}
