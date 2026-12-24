using MediCareLocal.Infrastructure.Clinics;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class ClinicIndexes : IMigration
{
    public string Id => "2026-12-24-clinic-indexes";

    public Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var keys = Builders<ClinicDocument>.IndexKeys;
        return database.GetCollection<ClinicDocument>(ClinicDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<ClinicDocument>(keys.Geo2DSphere(clinic => clinic.Location)),
                new CreateIndexModel<ClinicDocument>(keys.Ascending(clinic => clinic.Status).Ascending(clinic => clinic.PinCode)),
                new CreateIndexModel<ClinicDocument>(keys.Ascending(clinic => clinic.Slug), new CreateIndexOptions { Unique = true }),
            ],
            cancellationToken);
    }
}
