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
        var unique = new CreateIndexOptions { Unique = true };
        var doctors = Builders<DoctorDocument>.IndexKeys;
        await database.GetCollection<DoctorDocument>(DoctorDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<DoctorDocument>(doctors.Ascending(doctor => doctor.RegistrationKey), unique),
                new CreateIndexModel<DoctorDocument>(doctors.Ascending(doctor => doctor.Slug), unique),
            ],
            cancellationToken);

        // A unique index still accepts one doctor without a number, so the database refuses that by itself (BR-1).
        var text = new BsonDocument { ["bsonType"] = "string", ["pattern"] = @"\S" };
        await database.RunCommandAsync<BsonDocument>(
            new BsonDocument
            {
                ["collMod"] = DoctorDocument.Collection,
                ["validator"] = new BsonDocument("$jsonSchema", new BsonDocument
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
            cancellationToken: cancellationToken);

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
}
