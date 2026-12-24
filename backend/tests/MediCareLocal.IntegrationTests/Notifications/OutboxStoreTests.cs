using MediCareLocal.Infrastructure.Messaging;
using MongoDB.Bson;

namespace MediCareLocal.IntegrationTests.Notifications;

public sealed class OutboxStoreTests(SharedDependencies shared) : IAsyncDisposable
{
    private readonly TestDatabase _database = new(shared);
    private readonly MovableTime _time = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private OutboxStore Store => new(_database.Mongo, _time);

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Take_WhenTwentyWorkersAtOnce_OnlyOneGetsTheEvent()
    {
        await AddEvent();

        var taken = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => Store.TakeAsync(Cancel), Cancel)));

        Assert.Single(taken, record => record is not null);
    }

    [Fact]
    public async Task Take_WhenTheHolderCrashed_IsPossibleAfterTheLease()
    {
        await AddEvent();
        Assert.NotNull(await Store.TakeAsync(Cancel));

        _time.Pass(TimeSpan.FromSeconds(29));
        Assert.Null(await Store.TakeAsync(Cancel));

        _time.Pass(TimeSpan.FromSeconds(1));
        Assert.NotNull(await Store.TakeAsync(Cancel));
    }

    [Fact]
    public async Task Release_MakesTheEventWait()
    {
        await AddEvent();
        var taken = await Store.TakeAsync(Cancel);
        await Store.ReleaseAsync(taken!, TimeSpan.FromSeconds(10), Cancel);
        Assert.Null(await Store.TakeAsync(Cancel));

        _time.Pass(TimeSpan.FromSeconds(10));
        Assert.NotNull(await Store.TakeAsync(Cancel));
    }

    [Fact]
    public async Task Release_AfterAnotherWorkerTookOver_ChangesNothing()
    {
        await AddEvent();
        var slow = await Store.TakeAsync(Cancel);
        _time.Pass(TimeSpan.FromSeconds(30));
        var current = await Store.TakeAsync(Cancel);

        await Store.ReleaseAsync(slow!, TimeSpan.Zero, Cancel);

        Assert.Null(await Store.TakeAsync(Cancel));
        await Store.MarkSentAsync(current!, Cancel);
        Assert.Equal("SENT", Assert.Single(await _database.All("outbox"))["status"].AsString);
    }

    private Task AddEvent()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        return _database.Collection("outbox").InsertOneAsync(
            new BsonDocument
            {
                ["eventId"] = "event-1",
                ["type"] = "BOOKING_CONFIRMED",
                ["payload"] = new BsonDocument("bookingId", "b1"),
                ["status"] = "PENDING",
                ["attempts"] = 0,
                ["nextAttemptAt"] = now,
                ["leaseUntil"] = BsonNull.Value,
                ["createdAt"] = now,
                ["updatedAt"] = now,
                ["schemaVersion"] = 1,
            },
            cancellationToken: Cancel);
    }
}
