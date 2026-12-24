using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests;

public sealed class UnitOfWorkTests(SharedDependencies shared) : IAsyncLifetime
{
    private const string Clinics = "clinics";
    private static readonly ObjectId ClinicId = ObjectId.Parse("65f0c0ffee65f0c0ffee65f0");
    private static readonly AuditEntry Audit = new("CLINIC_UPDATED", "clinic", ClinicId.ToString(), "phone");

    private readonly TestDatabase _database = new(shared);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() =>
        await _database.Collection(Clinics).InsertOneAsync(new BsonDocument { ["_id"] = ClinicId, ["visits"] = 0 }, cancellationToken: Cancel);

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Run_WhenItSucceeds_SavesChangeAuditAndEvent()
    {
        var result = await Run(async (transaction, session) =>
        {
            await AddVisit(session);
            transaction.Audit(Audit);
            transaction.Publish(new OutboxEvent("CLINIC_SUBMITTED", ("clinicId", ClinicId.ToString())));
            return Result.Success(7);
        });

        Assert.Equal(7, result.Value);
        Assert.Equal(1, await Visits());

        var audit = Assert.Single(await _database.All("auditLogs"));
        Assert.Equal(
            ["_id", "actorType", "actorId", "action", "entityType", "entityId", "changedFields", "traceId", "at", "createdAt", "updatedAt", "schemaVersion"],
            audit.Names);
        Assert.Equal("STAFF", audit["actorType"].AsString);
        Assert.Equal(ObjectId.Parse("65f0c0ffee65f0c0ffee65aa"), audit["actorId"].AsObjectId);
        Assert.Equal(ClinicId, audit["entityId"].AsObjectId);
        Assert.Equal(new BsonArray { "phone" }, audit["changedFields"].AsBsonArray);
        Assert.Equal("0af7651916cd43dd8448eb211c80319c", audit["traceId"].AsString);

        var outbox = Assert.Single(await _database.All("outbox"));
        Assert.Equal("CLINIC_SUBMITTED", outbox["type"].AsString);
        Assert.Equal("PENDING", outbox["status"].AsString);
        Assert.Equal(new BsonDocument("clinicId", ClinicId), outbox["payload"].AsBsonDocument);
        Assert.Equal(0, outbox["attempts"].AsInt32);
    }

    [Fact]
    public async Task Run_WhenItReturnsAnError_SavesNothing()
    {
        var result = await Run(async (transaction, session) =>
        {
            await AddVisit(session);
            transaction.Audit(Audit);
            transaction.Publish(new OutboxEvent("CLINIC_SUBMITTED"));
            return (Result<int>)new Error(ErrorCode.InvalidStateChange, "No.");
        });

        Assert.Equal(ErrorCode.InvalidStateChange, result.Error?.Code);
        await AssertNothingSaved();
    }

    [Fact]
    public async Task Run_WhenItThrows_SavesNothing()
    {
        await Assert.ThrowsAsync<TimeZoneNotFoundException>(() => Run<Result>(async (transaction, session) =>
        {
            await AddVisit(session);
            transaction.Audit(Audit);
            throw new TimeZoneNotFoundException();
        }));

        await AssertNothingSaved();
    }

    [Fact]
    public async Task Run_WhenSavingFailsAfterTheAuditRecord_SavesNothing()
    {
        // The audit record is written before the event, so refusing the event fails the last step.
        await _database.Mongo.CreateCollectionAsync(
            "outbox",
            new CreateCollectionOptions<BsonDocument> { Validator = new BsonDocument("type", "NEVER") },
            Cancel);

        await Assert.ThrowsAnyAsync<MongoException>(() => Run(async (transaction, session) =>
        {
            await AddVisit(session);
            transaction.Audit(Audit);
            transaction.Publish(new OutboxEvent("CLINIC_SUBMITTED"));
            return Result.Success();
        }));

        await AssertNothingSaved();
    }

    [Fact]
    public async Task Run_WhenAWriteIsNotAudited_IsRefused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run(async (_, session) =>
        {
            await AddVisit(session);
            return Result.Success();
        }));

        await AssertNothingSaved();
    }

    [Fact]
    public async Task Run_WhenItCollides_RunsAgainAndAuditsOnce()
    {
        var attempts = 0;

        await Run(async (transaction, session) =>
        {
            attempts++;
            await Collection.Find(session.ForRead(), Clinic).SingleAsync(Cancel);
            transaction.Audit(Audit);
            if (attempts == 1)
            {
                await Collection.UpdateOneAsync(Clinic, OneVisit, cancellationToken: Cancel);
            }

            await AddVisit(session);
            return Result.Success();
        });

        Assert.Equal(2, attempts);
        Assert.Equal(2, await Visits());
        Assert.Single(await _database.All("auditLogs"));
    }

    [Fact]
    public async Task Run_InsideAnother_IsRefused()
    {
        await using var scope = _database.NewScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.RunAsync(
            (_, cancel) => unitOfWork.RunAsync((_, _) => Task.FromResult(Result.Success()), cancel), Cancel));
    }

    [Fact]
    public async Task Session_OutsideAUnitOfWork_Throws()
    {
        await using var scope = _database.NewScope();
        var session = scope.ServiceProvider.GetRequiredService<MongoSession>();

        Assert.Throws<InvalidOperationException>(() => session.ForWrite());
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().RunAsync((_, _) => Task.FromResult(Result.Success()), Cancel);
        Assert.Throws<InvalidOperationException>(() => session.ForWrite());
    }

    private static FilterDefinition<BsonDocument> Clinic => Builders<BsonDocument>.Filter.Eq("_id", ClinicId);

    private static UpdateDefinition<BsonDocument> OneVisit => Builders<BsonDocument>.Update.Inc("visits", 1);

    private IMongoCollection<BsonDocument> Collection => _database.Collection(Clinics);

    private async Task<TResult> Run<TResult>(Func<ITransaction, MongoSession, Task<TResult>> work)
        where TResult : Result
    {
        await using var scope = _database.NewScope();
        var session = scope.ServiceProvider.GetRequiredService<MongoSession>();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .RunAsync((transaction, _) => work(transaction, session), Cancel);
    }

    private Task AddVisit(MongoSession session) =>
        Collection.UpdateOneAsync(session.ForWrite(), Clinic, OneVisit, cancellationToken: Cancel);

    private async Task<int> Visits() => (await Collection.Find(Clinic).SingleAsync(Cancel))["visits"].AsInt32;

    private async Task AssertNothingSaved()
    {
        Assert.Equal(0, await Visits());
        Assert.Empty(await _database.All("auditLogs"));
        Assert.Empty(await _database.All("outbox"));
    }
}
