using MediCareLocal.Infrastructure.Certificates;
using MediCareLocal.Infrastructure.Doctors;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

internal sealed class CertificateIndexes : IMigration
{
    // After doctor-indexes, which creates the collection.
    public string Id => "2026-12-24-doctor-verification";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var certificates = Builders<CertificateDocument>.IndexKeys;
        await database.GetCollection<CertificateDocument>(CertificateDocument.Collection).Indexes.CreateManyAsync(
            [
                new CreateIndexModel<CertificateDocument>(
                    certificates.Ascending(certificate => certificate.DoctorId), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<CertificateDocument>(certificates.Ascending(certificate => certificate.DeleteAfter)),
                new CreateIndexModel<CertificateDocument>(certificates.Ascending(certificate => certificate.StorageKey)),
            ],
            cancellationToken);

        // The number is the part of the key after the council, which never has a colon.
        var doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);
        var number = new BsonDocument("$arrayElemAt", new BsonArray { new BsonDocument("$split", new BsonArray { "$registrationKey", ":" }), 1 });
        await doctors.UpdateManyAsync(
            Builders<DoctorDocument>.Filter.Exists(doctor => doctor.RegistrationNumberKey, exists: false),
            Builders<DoctorDocument>.Update.Pipeline(new BsonDocument[] { new("$set", new BsonDocument("registrationNumberKey", number)) }),
            cancellationToken: cancellationToken);
        await doctors.Indexes.CreateOneAsync(
            new CreateIndexModel<DoctorDocument>(Builders<DoctorDocument>.IndexKeys.Ascending(doctor => doctor.RegistrationNumberKey)),
            cancellationToken: cancellationToken);
    }
}
