using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Doctors;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class DoctorIndexes : IMigration
{
    public string Id => "2026-12-24-doctor-indexes";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        await CreateDoctorsAsync(database, cancellationToken);

        var unique = new CreateIndexOptions { Unique = true };
        var doctors = Builders<DoctorDocument>.IndexKeys;
        await database.GetCollection<DoctorDocument>(DoctorDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<DoctorDocument>(doctors.Ascending(doctor => doctor.RegistrationKey), unique),
                new CreateIndexModel<DoctorDocument>(doctors.Ascending(doctor => doctor.Slug), unique),
            ],
            cancellationToken);

        var links = Builders<AffiliationDocument>.IndexKeys;
        await database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<AffiliationDocument>(links.Ascending(link => link.ClinicId).Ascending(link => link.DoctorId), unique),
                new CreateIndexModel<AffiliationDocument>(links.Ascending(link => link.DoctorId).Ascending(link => link.Status)),
            ],
            cancellationToken);

        await database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection).Indexes.CreateOneAsync(
            new CreateIndexModel<StaffUserDocument>(Builders<StaffUserDocument>.IndexKeys.Ascending(user => user.DoctorId)),
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// A unique index still accepts one doctor without a number, so the collection refuses that by itself (BR-1).
    /// The user of the app may give a rule to a new collection only. The index of the categories has already
    /// created this one, so it is made again. Nothing could add a doctor before this migration.
    /// </summary>
    private static async Task CreateDoctorsAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var doctors = database.GetCollection<BsonDocument>(DoctorDocument.Collection);
        if (await doctors.Find(FilterDefinition<BsonDocument>.Empty).Limit(1).AnyAsync(cancellationToken))
        {
            throw new InvalidOperationException("There are doctors already, so their collection cannot be made again.");
        }

        await database.DropCollectionAsync(DoctorDocument.Collection, cancellationToken);
        var text = new BsonDocument { ["bsonType"] = "string", ["pattern"] = @"\S" };
        await database.CreateCollectionAsync(
            DoctorDocument.Collection,
            new CreateCollectionOptions<BsonDocument>
            {
                Validator = new BsonDocument("$jsonSchema", new BsonDocument
                {
                    ["required"] = new BsonArray { "registrationNumber", "registrationCouncil", "registrationKey" },
                    ["properties"] = new BsonDocument
                    {
                        ["registrationNumber"] = text,
                        ["registrationCouncil"] = text,
                        ["registrationKey"] = text,
                    },
                }),
            },
            cancellationToken);
        await new CategoryIndexes().RunAsync(database, cancellationToken);
    }
}
