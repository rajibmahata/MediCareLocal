using MediCareLocal.Application.Access;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Infrastructure.Access;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Access;

public sealed class TenantFilterTests(SharedDependencies shared) : IAsyncLifetime
{
    private static readonly string OwnerId = EntityId.New();

    private static readonly TenantFields<ProbeRecord> Owners = new()
    {
        Patient = record => record.PatientId,
        Doctor = record => record.DoctorId,
        Clinic = record => record.ClinicId,
    };

    private readonly TestDatabase _database = new(shared);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private IMongoCollection<ProbeRecord> Records => _database.Mongo.GetCollection<ProbeRecord>(ProbeRecord.Collection);

    // The same id is used as clinic, doctor and patient, so a filter on the wrong field finds the wrong record.
    public async ValueTask InitializeAsync() => await Records.InsertManyAsync(
        [
            new ProbeRecord { Id = ObjectId.GenerateNewId(), ClinicId = ObjectId.Parse(OwnerId), DoctorId = null, PatientId = ObjectId.GenerateNewId() },
            new ProbeRecord { Id = ObjectId.GenerateNewId(), ClinicId = ObjectId.GenerateNewId(), DoctorId = ObjectId.Parse(OwnerId), PatientId = ObjectId.GenerateNewId() },
            new ProbeRecord { Id = ObjectId.GenerateNewId(), ClinicId = ObjectId.GenerateNewId(), DoctorId = null, PatientId = ObjectId.Parse(OwnerId) },
        ],
        cancellationToken: Cancel);

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Filter_FindsOnlyTheRecordsOfTheOwner()
    {
        Assert.Equal(OwnerId, Assert.Single(await Find(Tenant.OfClinic(OwnerId))).ClinicId.ToString());
        Assert.Equal(OwnerId, Assert.Single(await Find(Tenant.OfDoctor(OwnerId))).DoctorId.ToString());
        Assert.Equal(OwnerId, Assert.Single(await Find(Tenant.OfPatient(OwnerId))).PatientId.ToString());
        Assert.Empty(await Find(Tenant.OfClinic(EntityId.New())));
    }

    [Fact]
    public async Task Filter_WithoutAnOwner_FindsNothing()
    {
        Assert.Empty(await Find(Tenant.None));
        Assert.Empty(await Find(Tenant.OfClinic(null)));
        Assert.Empty(await Find(Tenant.OfDoctor("")));
    }

    [Fact]
    public async Task Filter_WhenTheCollectionDoesNotNameThisOwner_FindsNothing()
    {
        var clinicOnly = new TenantFields<ProbeRecord> { Clinic = record => record.ClinicId };

        Assert.Empty(await Find(Tenant.OfDoctor(OwnerId), clinicOnly));
        Assert.Empty(await Find(Tenant.OfPatient(OwnerId), clinicOnly));
        Assert.Single(await Find(Tenant.OfClinic(OwnerId), clinicOnly));
    }

    [Fact]
    public async Task Filter_ForAdminsAndTheWorker_FindsEverything() =>
        Assert.Equal(3, (await Find(Tenant.Platform)).Count);

    private Task<List<ProbeRecord>> Find(Tenant tenant, TenantFields<ProbeRecord>? fields = null) =>
        Records.Find(new TenantFilter(new Caller(tenant)).Of(fields ?? Owners)).ToListAsync(Cancel);

    private sealed record Caller(Tenant Tenant) : ICaller
    {
        public Actor Actor => Actor.Anonymous;

        public string TraceId => "";
    }
}
